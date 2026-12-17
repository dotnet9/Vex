using System.IO;
using System.Text;

namespace Vex.Cli;

internal static class CliDocumentCommands
{
    public static int RunNew(string[] args)
    {
        var file = args.FirstOrDefault(arg => !arg.StartsWith('-'));
        if (string.IsNullOrEmpty(file))
        {
            Console.Error.WriteLine("用法: vex new <file.md>");
            return CliLauncher.UsageError;
        }
        if (File.Exists(file))
        {
            Console.Error.WriteLine($"错误: 文件已存在 {file}");
            return CliLauncher.ExecutionFailure;
        }
        var directory = Path.GetDirectoryName(Path.GetFullPath(file));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var title = Path.GetFileNameWithoutExtension(file);
        File.WriteAllText(file, $"# {title}\n\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Console.Out.WriteLine($"已创建: {file}");
        return CliLauncher.Success;
    }
}
