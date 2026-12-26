using System;
using System.Linq;
using System.Text;
using LibGit2Sharp;

namespace Vex.Git;

public enum GitChangeKind
{
    Modified,
    Added,
    Deleted,
    Renamed,
    Untracked,
    Conflicted,
}

public sealed record ChangeEntry(string Path, GitChangeKind Kind, int LinesAdded = -1, int LinesDeleted = -1)
{
    public string KindLabel => Kind switch
    {
        GitChangeKind.Added => "A",
        GitChangeKind.Deleted => "D",
        GitChangeKind.Modified => "M",
        GitChangeKind.Renamed => "R",
        GitChangeKind.Conflicted => "C",
        _ => "?",
    };

    public bool HasLineStats => LinesAdded >= 0 && LinesDeleted >= 0;
}

public sealed record CommitInfo(string Sha, string Message, string Author, DateTimeOffset When, string? Tag = null);

public sealed record CommitFileChange(string Path, GitChangeKind Kind);

public sealed record DiffLine(char Kind, string Text);

public sealed record DiffHunk(string Header, IReadOnlyList<DiffLine> Lines);

public sealed record TextDiff(string OldPath, IReadOnlyList<DiffHunk> Hunks);

public sealed class GitService : IDisposable
{
    private readonly string _repoRoot;
    private readonly object _repoGate = new();
    private Repository? _repo;

    public GitService(string repoRoot) => _repoRoot = RepoPaths.Resolve(repoRoot);

        private Repository Repo()
    {
        lock (_repoGate)
        {
            _repo ??= new Repository(_repoRoot);
            return _repo;
        }
    }

        private static string RelativeOf(Repository repo, string path)
    {
        if (!Path.IsPathRooted(path))
        {
            return path;
        }
        var full = RepoPaths.Resolve(path);
        return Path.GetRelativePath(repo.Info.WorkingDirectory, full);
    }

    public void Dispose()
    {
        lock (_repoGate)
        {
            _repo?.Dispose();
            _repo = null;
        }
    }

        public bool Owns(string repoRoot) =>
        string.Equals(RepoPaths.Resolve(_repoRoot), RepoPaths.Resolve(repoRoot), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        public static bool IsRepository(string path) =>
        !string.IsNullOrWhiteSpace(path) && Directory.Exists(path) && Repository.IsValid(path);

        public static string? FindRepositoryRoot(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return null;
        }

        var discovered = Repository.Discover(path);
        if (string.IsNullOrEmpty(discovered))
        {
            return null;
        }

        var gitDir = Path.GetFullPath(discovered).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(Path.GetFileName(gitDir), ".git", StringComparison.OrdinalIgnoreCase))
        {
            
            return null;
        }

        var workdir = Path.GetDirectoryName(gitDir);
        return string.IsNullOrEmpty(workdir) ? null : workdir;
    }

        public static void InitRepository(string path)
    {
        Repository.Init(path);
        var headPath = System.IO.Path.Combine(path, ".git", "HEAD");
        if (File.Exists(headPath)) File.WriteAllText(headPath, "ref: refs/heads/main\n");
    }

    public RepositoryStatus Status()
    {
        var repo = Repo();
        return repo.RetrieveStatus(new StatusOptions { IncludeUntracked = true });
    }

        public IReadOnlyCollection<string> TrackedIndexPaths()
    {
        lock (_repoGate)
        {
            return Repo().Index.Select(entry => entry.Path.Replace('\\', '/')).ToList();
        }
    }

        public (string Branch, int? AheadBy, int? BehindBy) BranchState()
    {
        var repo = Repo();
        var head = repo.Head;
        var tracking = head.TrackingDetails;
        return (head.FriendlyName, tracking?.AheadBy ?? 0, tracking?.BehindBy ?? 0);
    }

        public IReadOnlyList<ChangeEntry> Changes()
    {
        var pending = new List<(string Path, GitChangeKind Kind)>();
        foreach (var item in Status())
        {
            var path = item.FilePath.Replace('\\', '/');
            GitChangeKind kind;
            if (item.State.HasFlag(FileStatus.Conflicted)) kind = GitChangeKind.Conflicted;
            else if (item.State.HasFlag(FileStatus.NewInWorkdir)) kind = GitChangeKind.Untracked;
            else if (item.State.HasFlag(FileStatus.NewInIndex)) kind = GitChangeKind.Added;
            else if (item.State.HasFlag(FileStatus.DeletedFromWorkdir) || item.State.HasFlag(FileStatus.DeletedFromIndex)) kind = GitChangeKind.Deleted;
            else if (item.State.HasFlag(FileStatus.RenamedInWorkdir) || item.State.HasFlag(FileStatus.RenamedInIndex)) kind = GitChangeKind.Renamed;
            else if (item.State.HasFlag(FileStatus.ModifiedInWorkdir) || item.State.HasFlag(FileStatus.ModifiedInIndex)) kind = GitChangeKind.Modified;
            else continue;
            pending.Add((path, kind));
        }

        var lineStats = CountLineStats(pending.Select(p => p.Path));
        return pending
            .Select(p => new ChangeEntry(p.Path, p.Kind, lineStats.GetValueOrDefault(p.Path, (-1, -1)).Item1, lineStats.GetValueOrDefault(p.Path, (-1, -1)).Item2))
            .ToList();
    }

        private Dictionary<string, (int Added, int Deleted)> CountLineStats(IEnumerable<string> paths)
    {
        var stats = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var repo = Repo();
            var tip = repo.Head.Tip;
            foreach (var path in paths)
            {
                var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
                var resolution = TextConvResolver.Resolve(_repoRoot, path);
                if (resolution.Disabled) continue; 
                if (new FileInfo(full).Length > 1024 * 1024) continue; 
                IReadOnlyList<string> oldLines, newLines;
                if (ShouldConvert(path, resolution))
                {
                    
                    Func<Stream?> openOld = tip?.Tree[path]?.Target is Blob oldBlob ? () => oldBlob.GetContentStream() : () => null;
                    var oldText = ConvertSide(path, resolution, openOld);
                    var newText = ConvertSide(path, resolution, () => OpenWorkingStream(path));
                    if (oldText is null || newText is null) continue;
                    oldLines = TextDiffBuilder.SplitLines(oldText);
                    newLines = TextDiffBuilder.SplitLines(newText);
                }
                else
                {
                    if (IsBinaryPath(path) || StreamHasNul(tip?.Tree[path]?.Target as Blob) || FileHasNul(full)) continue;
                    newLines = ReadWorkingLines(path);
                    oldLines = [];
                    if (tip is not null && tip.Tree[path]?.Target is Blob blobForLines)
                    {
                        oldLines = TextDiffBuilder.ReadBlobLines(blobForLines);
                    }
                }
                var (added, deleted) = TextDiffBuilder.CountRows(oldLines, newLines);
                stats[path.Replace('\\', '/')] = (added, deleted);
            }
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitService] {ex}", ex);
            
        }

        
        foreach (var path in paths)
        {
            if (stats.ContainsKey(path)) continue;
            try
            {
                var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
                if (File.Exists(full) && !IsBinaryPath(path) && !DocumentTextExtractor.IsConvertiblePath(path)
                    && !TextConvResolver.Resolve(_repoRoot, path).Disabled)
                {
                    stats[path] = (File.ReadLines(full).Count(), 0);
                }
            }
            catch (Exception ex)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[GitService] {ex}", ex);
                
            }
        }
        return stats;
    }

        private static bool IsBinaryPath(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".ico" or ".zip" or ".dll" or ".exe"
            or ".doc" or ".xls" or ".ppt" or ".odt";
    }

        private static bool ShouldConvert(string path, TextConvResolver.Resolution resolution) =>
        !resolution.Disabled && (resolution.HasCommand || DocumentTextExtractor.IsConvertiblePath(path));

        private static string? ConvertSide(string path, TextConvResolver.Resolution resolution, Func<Stream?> open)
    {
        using var original = open();
        if (original is null) return string.Empty;
        var buffered = new MemoryStream();
        original.CopyTo(buffered);
        buffered.Seek(0, SeekOrigin.Begin);
        var converted = TextConvResolver.TryConvert(resolution.Command, buffered);
        if (converted is not null) return converted;
        buffered.Seek(0, SeekOrigin.Begin);
        if (DocumentTextExtractor.IsConvertiblePath(path))
        {
            return DocumentTextExtractor.TryExtract(buffered, path);
        }
        using var reader = new StreamReader(buffered, Encoding.UTF8);
        return reader.ReadToEnd();
    }

        private static TextDiff? ConvertedDiff(string path, TextConvResolver.Resolution resolution, Func<Stream?> openOld, Func<Stream?> openNew)
    {
        var oldText = ConvertSide(path, resolution, openOld);
        var newText = ConvertSide(path, resolution, openNew);
        if (oldText is null || newText is null) return null;
        if (oldText.Length == 0 && newText.Length == 0) return null;
        return TextDiffBuilder.BuildFromText(path, oldText, newText);
    }

        private Stream? OpenWorkingStream(string path)
    {
        var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        return File.Exists(full) ? File.OpenRead(full) : null;
    }

        private static bool StreamHasNul(Blob? blob)
    {
        if (blob is null) return false;
        using var stream = blob.GetContentStream();
        return HasNulPrefix(stream);
    }

    private static bool FileHasNul(string fullPath)
    {
        if (!File.Exists(fullPath)) return false;
        using var stream = File.OpenRead(fullPath);
        return HasNulPrefix(stream);
    }

    private static bool HasNulPrefix(Stream stream)
    {
        Span<byte> buffer = stackalloc byte[8192];
        var read = stream.Read(buffer);
        return buffer[..read].IndexOf((byte)0) >= 0;
    }

    public IReadOnlyList<CommitInfo> History(int count = 30) => History(skip: 0, count);

        public IReadOnlyList<CommitInfo> History(int skip, int count)
    {
        var repo = Repo();
        var tags = TagLookup(repo);
        return repo.Commits.Skip(skip).Take(count)
            .Select(c => new CommitInfo(c.Sha[..7], c.MessageShort, c.Author.Name, c.Author.When, tags.GetValueOrDefault(c.Sha)))
            .ToList();
    }

        private static Dictionary<string, string> TagLookup(Repository repo)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var tag in repo.Tags)
        {
            var sha = tag.Target is LibGit2Sharp.Commit commit ? commit.Sha : tag.Target?.Sha;
            if (sha is not null && !map.ContainsKey(sha)) map[sha] = tag.FriendlyName;
        }
        return map;
    }

        public IReadOnlyList<CommitFileChange> CommitChanges(string sha)
    {
        var repo = Repo();
        var commit = FindCommit(repo, sha);
        if (!commit.Parents.Any())
        {
            var changes = new List<CommitFileChange>();
            CollectTreeChanges(commit.Tree, changes);
            return changes;
        }
        var treeChanges = repo.Diff.Compare<TreeChanges>(commit.Parents.First().Tree, commit.Tree);
        return treeChanges.Select(c => new CommitFileChange(c.Path.Replace('\\', '/'), KindOf(c.Status))).Distinct().ToList();
    }

    private static void CollectTreeChanges(LibGit2Sharp.Tree tree, List<CommitFileChange> list)
    {
        foreach (var entry in tree)
        {
            if (entry.Target is LibGit2Sharp.Tree sub) CollectTreeChanges(sub, list);
            else if (entry.Target is LibGit2Sharp.Blob) list.Add(new CommitFileChange(entry.Path.Replace('\\', '/'), GitChangeKind.Added));
        }
    }

    private static GitChangeKind KindOf(LibGit2Sharp.ChangeKind status) => status switch
    {
        LibGit2Sharp.ChangeKind.Added => GitChangeKind.Added,
        LibGit2Sharp.ChangeKind.Deleted => GitChangeKind.Deleted,
        LibGit2Sharp.ChangeKind.Renamed => GitChangeKind.Renamed,
        LibGit2Sharp.ChangeKind.Copied => GitChangeKind.Added,
        _ => GitChangeKind.Modified,
    };

    private static LibGit2Sharp.Commit FindCommit(Repository repo, string sha) =>
        repo.Commits.FirstOrDefault(c => c.Sha.StartsWith(sha, StringComparison.OrdinalIgnoreCase))
        ?? throw new GitServiceException(GitServiceError.CommitNotFound, Lang.T(Lang.Errors.CommitNotFoundFormat, sha), sha);

        public TextDiff? TextDiff(string path)
    {
        var repo = Repo();
        var tip = repo.Head.Tip;
        
        if (tip == null || tip.Tree[path] == null)
        {
            return ReadFileAsAdded(path);
        }
        var headBlob = tip.Tree[path]?.Target as Blob;
        
        var resolution = TextConvResolver.Resolve(_repoRoot, path);
        if (resolution.Disabled) return null;
        if (ShouldConvert(path, resolution))
        {
            Func<Stream?> openOld = headBlob is null ? () => null : () => headBlob.GetContentStream();
            return ConvertedDiff(path, resolution, openOld, () => OpenWorkingStream(path));
        }
        
        
        var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        if (StreamHasNul(headBlob) || FileHasNul(full)) return null;
        var oldLines = headBlob is null ? [] : TextDiffBuilder.ReadBlobLines(headBlob);
        var newLines = ReadWorkingLines(path);
        if (oldLines.Count == 0 && newLines.Count == 0) return null;
        return TextDiffBuilder.Build(path, oldLines, newLines);
    }

    private TextDiff? ReadFileAsAdded(string path)
    {
        var resolution = TextConvResolver.Resolve(_repoRoot, path);
        if (IsBinaryPath(path) || resolution.Disabled) return null;
        var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return null;
        try
        {
            IReadOnlyList<DiffLine> lines;
            if (ShouldConvert(path, resolution))
            {
                var text = ConvertSide(path, resolution, () => OpenWorkingStream(path));
                if (text is null) return null;
                lines = TextDiffBuilder.SplitLines(text).Select(l => new DiffLine('+', l)).ToList();
            }
            else
            {
                if (FileHasNul(full)) return null;
                lines = File.ReadAllLines(full).Select(l => new DiffLine('+', l)).ToList();
            }
            return new TextDiff(path, [new DiffHunk("@@ -0,0 +1," + lines.Count + " @@", lines)]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

        public TextDiff? CommitTextDiff(string sha, string path)
    {
        var repo = Repo();
        var commit = FindCommit(repo, sha);
        var resolution = TextConvResolver.Resolve(_repoRoot, path);
        var parent = commit.Parents.FirstOrDefault();
        if (parent is null)
        {
            
            var blob = commit.Tree[path]?.Target as LibGit2Sharp.Blob;
            if (blob is null) return null;
            if (resolution.Disabled) return null;
            if (ShouldConvert(path, resolution))
            {
                var converted = ConvertSide(path, resolution, blob.GetContentStream);
                if (converted is null) return null;
                var convertedLines = TextDiffBuilder.SplitLines(converted).Select(l => new DiffLine('+', l)).ToList();
                return new TextDiff(path, [new DiffHunk("@@ -0,0 +1," + convertedLines.Count + " @@", convertedLines)]);
            }
            if (IsBinaryPath(path) || StreamHasNul(blob)) return null;
            using var reader = new StreamReader(blob.GetContentStream(), Encoding.UTF8);
            var lines = new List<DiffLine>();
            string? line;
            while ((line = reader.ReadLine()) is not null) lines.Add(new DiffLine('+', line));
            return new TextDiff(path, [new DiffHunk("@@ -0,0 +1," + lines.Count + " @@", lines)]);
        }
        
        var parentBlob = parent.Tree[path]?.Target as Blob;
        var commitBlob = commit.Tree[path]?.Target as Blob;
        if (parentBlob is null && commitBlob is null) return null;
        if (resolution.Disabled) return null;
        if (ShouldConvert(path, resolution))
        {
            Func<Stream?> openParent = parentBlob is null ? () => null : () => parentBlob.GetContentStream();
            Func<Stream?> openCommit = commitBlob is null ? () => null : () => commitBlob.GetContentStream();
            return ConvertedDiff(path, resolution, openParent, openCommit);
        }
        if (StreamHasNul(parentBlob) || StreamHasNul(commitBlob)) return null;
        var oldLines = parentBlob is null ? [] : TextDiffBuilder.ReadBlobLines(parentBlob);
        var newLines = commitBlob is null ? [] : TextDiffBuilder.ReadBlobLines(commitBlob);
        return TextDiffBuilder.Build(path, oldLines, newLines);
    }

    private static TextDiff? ParsePatchContent(string path, string? content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Contains("Binary files", StringComparison.Ordinal)) return null;
        return ParsePatch(path, content);
    }

        public static TextDiff ParsePatch(string path, string content)
    {
        var hunks = new List<DiffHunk>();
        List<DiffLine>? current = null;
        
        var rows = content.Split('\n');
        if (rows.Length > 0 && rows[^1].Length == 0) rows = rows[..^1];
        foreach (var raw in rows)
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("diff --git", StringComparison.Ordinal) ||
                line.StartsWith("index ", StringComparison.Ordinal) ||
                line.StartsWith("--- ", StringComparison.Ordinal) ||
                line.StartsWith("+++ ", StringComparison.Ordinal) ||
                line.StartsWith("new file", StringComparison.Ordinal) ||
                line.StartsWith("deleted file", StringComparison.Ordinal) ||
                line.StartsWith("similarity ", StringComparison.Ordinal) ||
                line.StartsWith("rename ", StringComparison.Ordinal))
            {
                continue;
            }
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                current = [];
                hunks.Add(new DiffHunk(line, current));
                continue;
            }
            if (current == null)
            {
                if (line.Length == 0) continue;
                current = [];
                hunks.Add(new DiffHunk(string.Empty, current));
            }
            if (line.Length == 0)
            {
                current.Add(new DiffLine(' ', string.Empty));
            }
            else if (line[0] is ' ' or '+' or '-')
            {
                current.Add(new DiffLine(line[0], line[1..]));
            }
        }
        return new TextDiff(path, hunks);
    }

        public static bool IsImageDiffPath(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".ico" or ".bmp";
    }

        public (Stream? Old, Stream? New) OpenImageStreams(string path)
    {
        var repo = Repo();
        var headBlob = repo.Head.Tip?.Tree[path]?.Target as Blob;
        return (headBlob?.GetContentStream(), OpenWorkingStream(path));
    }

        public (Stream? Old, Stream? New) OpenCommitImageStreams(string sha, string path)
    {
        var repo = Repo();
        var commit = FindCommit(repo, sha);
        var parent = commit.Parents.FirstOrDefault();
        var parentBlob = parent?.Tree[path]?.Target as Blob;
        var commitBlob = commit.Tree[path]?.Target as Blob;
        return (parentBlob?.GetContentStream(), commitBlob?.GetContentStream());
    }

        public Stream? OpenHeadStream(string path)
    {
        var repo = Repo();
        var entry = repo.Head.Tip?.Tree[path]?.Target as LibGit2Sharp.Blob;
        return entry?.GetContentStream();
    }

        public bool HasCommits()
    {
        var repo = Repo();
        return repo.Head.Tip is not null;
    }

        public bool HasIdentityGap
    {
        get
        {
            var repo = Repo();
            var (missing, _, _) = IdentityOf(repo);
            return missing;
        }
    }

        public void EnsureIdentity(string? userName, string? userEmail)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(userEmail)) return;
        var repo = Repo();
        var (missing, _, _) = IdentityOf(repo);
        if (missing) SetIdentity(userName.Trim(), userEmail.Trim());
    }

        public Commit CommitPaths(IEnumerable<string> paths, string message)
    {
        var repo = Repo();
        foreach (var path in paths)
        {
            Commands.Stage(repo, RelativeOf(repo, path));
        }
        var (missing, name, email) = IdentityOf(repo);
        if (missing)
        {
            throw new GitServiceException(GitServiceError.CommitIdentityMissing, Lang.T(Lang.Errors.CommitIdentityMissing));
        }
        var signature = new Signature(name, email, DateTimeOffset.Now);
        return repo.Commit(message, signature, signature);
    }

        public Commit? CommitAll(string message)
    {
        var repo = Repo();
        if (!repo.RetrieveStatus(new StatusOptions { IncludeUntracked = true }).IsDirty) return null;
        Commands.Stage(repo, "*");
        var (missing, name, email) = IdentityOf(repo);
        if (missing)
        {
            throw new GitServiceException(GitServiceError.CommitIdentityMissing, Lang.T(Lang.Errors.CommitIdentityMissing));
        }
        var signature = new Signature(name, email, DateTimeOffset.Now);
        return repo.Commit(message, signature, signature);
    }

        public void Discard(string path)
    {
        var repo = Repo();
        var relative = RelativeOf(repo, path);
        var inHead = repo.Head.Tip?.Tree[relative] != null;
        if (inHead)
        {
            repo.CheckoutPaths("HEAD", new[] { relative }, new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force });
            return;
        }
        try { repo.Index.Remove(relative); }
        catch (ArgumentException error) { CodeWF.Toolkit.Logging.Logger.Warn($"[GitService] {error.Message}", error); }
        var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        if (File.Exists(full)) File.Delete(full);
    }

        public int PullFastForward(string? pat)
    {
        var repo = Repo();
        var remote = repo.Network.Remotes["origin"] ?? throw new GitServiceException(GitServiceError.NoOriginRemote, Lang.T(Lang.Errors.NoOriginRemote));
        var before = repo.Head.TrackingDetails.BehindBy ?? 0;
        var options = new FetchOptions();
        var isHttps = !remote.Url.StartsWith("git@", StringComparison.OrdinalIgnoreCase)
            && !remote.Url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase);
        if (isHttps && !string.IsNullOrWhiteSpace(pat))
        {
            options.CredentialsProvider = (_, _, _) => new UsernamePasswordCredentials { Username = pat, Password = string.Empty };
        }
        try
        {
            repo.Network.Fetch(remote.Name, remote.FetchRefSpecs.Select(refSpec => refSpec.Specification), options);
        }
        catch (LibGit2SharpException error)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitService] libgit2 fetch failed, falling back to system git: {error.Message}", error);
            RunSystemGit($"fetch {remote.Name}");
        }
        var identity = IdentityOf(repo);
        var signature = new Signature(identity.Missing ? "Vex" : identity.Name, identity.Missing ? "vex@local" : identity.Email, DateTimeOffset.Now);
        var result = repo.MergeFetchedRefs(signature, new MergeOptions { FastForwardStrategy = FastForwardStrategy.FastForwardOnly });
        if (result.Status == MergeStatus.NonFastForward)
        {
            throw new GitServiceException(GitServiceError.NonFastForward, Lang.T(Lang.Errors.NonFastForward));
        }
        return (repo.Head.TrackingDetails.BehindBy ?? 0) == 0 ? before : 0;
    }

        public string? RemoteRawUrl()
    {
        try
        {
            var repo = Repo();
            return repo.Network.Remotes["origin"]?.Url;
        }
        catch (Exception ex)
        {
            CodeWF.Toolkit.Logging.Logger.Warn($"[GitService] {ex}", ex);
            return null;
        }
    }

        public void SetRemote(string url)
    {
        var repo = Repo();
        var remote = repo.Network.Remotes["origin"];
        if (remote is null) repo.Network.Remotes.Add("origin", url);
        else repo.Network.Remotes.Update("origin", r => r.Url = url);
    }

        public void RemoveRemote()
    {
        var repo = Repo();
        repo.Network.Remotes.Remove("origin");
    }

        public void TrackOrigin()
    {
        var repo = Repo();
        var remote = repo.Network.Remotes["origin"];
        if (remote is null) return;
        var branch = repo.Head;
        if (branch.IsTracking) return;
        repo.Branches.Update(branch, b => b.Remote = remote.Name, b => b.UpstreamBranch = $"refs/heads/{branch.FriendlyName}");
    }

        public string? RemoteUrl() => NormalizeRemoteUrl(RemoteRawUrl());

        public static string? NormalizeRemoteUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        url = url.Trim().TrimEnd('/');
        if (url.Contains('\\')) return null; 
        if (url.Length >= 2 && url[1] == ':' && char.IsAsciiLetter(url[0])) return null; 
        if (url.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) url = url[..^4];
        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            var hostPath = url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase) ? url["ssh://".Length..] : url;
            var at = hostPath.IndexOf('@');
            if (at >= 0) hostPath = hostPath[(at + 1)..];
            url = "https://" + hostPath.Replace(':', '/');
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !uri.Host.Contains('.')) return null; 
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        if (segments.Length < 2 || segments.Any(string.IsNullOrEmpty)) return null;
        return $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath.TrimEnd('/')}";
    }

        public string? CommitUrl(string sha) => RemoteUrl() is { } home ? $"{home}/commit/{sha}" : null;

        public string? RemoteCredentialHost() =>
        IsSshRemote() ? null : (RemoteUrl() is { } url && Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : null);

        public bool IsSshRemote()
    {
        var url = RemoteRawUrl();
        return url is not null && (url.StartsWith("git@", StringComparison.OrdinalIgnoreCase) || url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase));
    }

        

        public sealed record LocalBranchInfo(string Name, bool IsCurrent, DateTimeOffset? LastCommitTime);

        public IReadOnlyList<LocalBranchInfo> LocalBranches()
    {
        var repo = Repo();
        var current = repo.Head.FriendlyName;
        return repo.Branches
            .Where(b => !b.IsRemote)
            .OrderByDescending(b => b.Tip?.Author.When ?? DateTimeOffset.MinValue)
            .Select(b => new LocalBranchInfo(b.FriendlyName, b.FriendlyName == current, b.Tip?.Author.When))
            .ToList();
    }

        public void CheckoutBranch(string name)
    {
        var repo = Repo();
        LibGit2Sharp.Commands.Checkout(repo, name);
    }

        public void CreateBranch(string name, string? baseBranch = null)
    {
        var repo = Repo();
        var start = baseBranch is not null
            ? (repo.Branches[baseBranch]?.Tip ?? throw new GitServiceException(GitServiceError.BranchNotFound, Lang.T(Lang.Errors.BranchNotFoundFormat, baseBranch), baseBranch))
            : (repo.Head.Tip ?? throw new GitServiceException(GitServiceError.NoCommitsForTag, Lang.T(Lang.Errors.NoCommitsForTag)));
        repo.Branches.Add(name, start);
        LibGit2Sharp.Commands.Checkout(repo, name);
    }

        public void RenameBranch(string oldName, string newName)
    {
        var repo = Repo();
        repo.Branches.Rename(oldName, newName);
    }

        public void DeleteBranch(string name, bool force = false)
    {
        var repo = Repo();
        if (name == repo.Head.FriendlyName)
        {
            throw new GitServiceException(GitServiceError.BranchIsCurrent, Lang.T(Lang.Errors.BranchIsCurrent), name);
        }
        var branch = repo.Branches[name] ?? throw new GitServiceException(GitServiceError.BranchNotFound, Lang.T(Lang.Errors.BranchNotFoundFormat, name), name);
        repo.Branches.Remove(name, force);
    }

        public string MergeBranchInto(string name)
    {
        var repo = Repo();
        var branch = repo.Branches[name] ?? throw new GitServiceException(GitServiceError.BranchNotFound, Lang.T(Lang.Errors.BranchNotFoundFormat, name), name);
        var identity = IdentityOf(repo);
        var signature = new Signature(identity.Missing ? "Vex" : identity.Name, identity.Missing ? "vex@local" : identity.Email, DateTimeOffset.Now);
        var result = repo.Merge(branch, signature, new MergeOptions());
        return result.Status switch
        {
            LibGit2Sharp.MergeStatus.UpToDate => "up-to-date",
            LibGit2Sharp.MergeStatus.Conflicts => throw new GitServiceException(GitServiceError.MergeConflicts, Lang.T(Lang.Errors.MergeConflictsFormat, name), name),
            _ => result.Commit is null ? "merged" : "merged " + result.Commit.Sha[..7],
        };
    }

        public void Fetch(string pat)
    {
        var repo = Repo();
        var remote = repo.Network.Remotes["origin"] ?? throw new GitServiceException(GitServiceError.NoOriginRemote, Lang.T(Lang.Errors.NoOriginRemote));
        var options = new FetchOptions();
        var isHttps = !remote.Url.StartsWith("git@", StringComparison.OrdinalIgnoreCase)
            && !remote.Url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase);
        if (isHttps && !string.IsNullOrWhiteSpace(pat))
        {
            options.CredentialsProvider = (_, _, _) => new UsernamePasswordCredentials { Username = pat, Password = string.Empty };
        }
        repo.Network.Fetch(remote.Name, Enumerable.Empty<string>(), options);
    }

        public void CreateTag(string name, string sha)
    {
        var repo = Repo();
        var commit = FindCommit(repo, sha);
        repo.Tags.Add(name, commit);
    }

    public void CreateTag(string name)
    {
        var repo = Repo();
        repo.Tags.Add(name, repo.Head.Tip ?? throw new GitServiceException(GitServiceError.NoCommitsForTag, Lang.T(Lang.Errors.NoCommitsForTag)));
    }

        public void Push(string pat, string remoteName = "origin", string? branch = null, string? tag = null)
    {
        var repo = Repo();
        {
            var remote = repo.Network.Remotes[remoteName] ?? throw new GitServiceException(GitServiceError.NoOriginRemote, Lang.T(Lang.Errors.NoOriginRemote));
            var pushRef = tag is not null ? $"refs/tags/{tag}" : $"refs/heads/{branch ?? repo.Head.FriendlyName}";
            if (remote.Url.StartsWith("git@", StringComparison.OrdinalIgnoreCase) ||
                remote.Url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase))
            {
                PushViaSystemGit(remoteName, pushRef);
                return;
            }
            try
            {
                repo.Network.Push(remote, pushRef, new PushOptions
                {
                    CredentialsProvider = (_, _, _) => new UsernamePasswordCredentials
                    {
                        Username = pat,
                        Password = string.Empty,
                    },
                });
            }
            catch (LibGit2SharpException error)
            {
                CodeWF.Toolkit.Logging.Logger.Warn($"[GitService] libgit2 push failed, falling back to system git: {error.Message}", error);
                RunSystemGit($"push {remoteName} {pushRef}");
            }
        }
    }

        private void PushViaSystemGit(string remoteName, string pushRef) => RunSystemGit($"push {remoteName} {pushRef}");

        private void RunSystemGit(string arguments)
    {
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "git",
            Arguments = arguments,
            WorkingDirectory = _repoRoot,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = System.Diagnostics.Process.Start(psi)!;
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit(120_000);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(error) ? $"git {arguments} 退出码 {process.ExitCode}" : error.Trim());
        }
    }

    public (string Name, string Email) Identity()
    {
        var repo = Repo();
        var identity = IdentityOf(repo);
        return (identity.Missing ? string.Empty : identity.Name, identity.Missing ? string.Empty : identity.Email);
    }

        public (bool Missing, string Name, string Email) IdentityOrDefault()
    {
        var repo = Repo();
        return IdentityOf(repo);
    }

    private static (bool Missing, string Name, string Email) IdentityOf(Repository repo)
    {
        var name = repo.Config.Get<string>("user.name")?.Value;
        var email = repo.Config.Get<string>("user.email")?.Value;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email))
        {
            return (true, string.Empty, string.Empty);
        }
        return (false, name, email);
    }

    public void SetIdentity(string name, string email)
    {
        var repo = Repo();
        repo.Config.Set("user.name", name);
        repo.Config.Set("user.email", email);
    }

        private List<string> ReadWorkingLines(string path)
    {
        var full = System.IO.Path.Combine(_repoRoot, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
        if (!File.Exists(full)) return [];
        return [.. File.ReadAllLines(full)];
    }

        public void AddToGitignore(string pattern)
    {
        var file = System.IO.Path.Combine(_repoRoot, ".gitignore");
        var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : [];
        if (lines.Any(l => string.Equals(l.Trim(), pattern.Trim(), StringComparison.Ordinal))) return;
        if (lines.Count > 0 && lines[^1].Trim().Length > 0) lines.Add(string.Empty);
        lines.Add(pattern);
        File.WriteAllLines(file, lines);
    }
}

public static class GitServiceError
{
    public const string CommitIdentityMissing = "commitIdentityMissing";
    public const string NoOriginRemote = "noOriginRemote";
    public const string NonFastForward = "nonFastForward";
    public const string NoCommitsForTag = "noCommitsForTag";
    public const string CommitNotFound = "commitNotFound";
    public const string BranchNotFound = "branchNotFound";
    public const string BranchIsCurrent = "branchIsCurrent";
    public const string MergeConflicts = "mergeConflicts";
}

public sealed class GitServiceException(string code, string message, string? sha = null) : InvalidOperationException(message)
{
    public string Code { get; } = code;
    public string? Sha { get; } = sha;
}
