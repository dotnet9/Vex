using Vex.Modules.Workspace.Services;

if (args.Length < 4)
{
    return 2;
}
var path = args[0];
var content = args[1];
var gateDirectory = args[2];
var identity = args[3];
try
{
    var store = new DocumentStore();
    await store.OpenAsync(path);
    await File.WriteAllTextAsync(Path.Combine(gateDirectory, identity + ".ready"), identity);
    var gate = Path.Combine(gateDirectory, "go-" + identity);
    while (!File.Exists(gate))
    {
        await Task.Delay(10);
    }
    await store.SaveAsync(path, content);
    await File.WriteAllTextAsync(Path.Combine(gateDirectory, identity + ".done"), "saved");
    return 0;
}
catch (DocumentConflictException)
{
    await File.WriteAllTextAsync(Path.Combine(gateDirectory, identity + ".done"), "conflict");
    return 30;
}
catch (Exception error)
{
    await File.WriteAllTextAsync(Path.Combine(gateDirectory, identity + ".error"), error.ToString());
    return error is IOException or UnauthorizedAccessException ? 31 : 1;
}
