using System.Diagnostics;
using System.Text;

if (args.Length == 1 && args[0] == "child")
{
    await Task.Delay(Timeout.InfiniteTimeSpan);
    return;
}

var mode = args.Length == 0 ? string.Empty : args[^1];
switch (mode)
{
    case "-version":
        Console.WriteLine("ffprobe version test-1.0");
        return;
    case "__fail__":
        Console.Error.WriteLine("intentional test failure");
        Environment.ExitCode = 7;
        return;
    case "__large__":
        Console.Out.Write(new string('o', 1024 * 1024));
        Console.Error.Write(new string('e', 1024 * 1024));
        return;
    case "__hang__":
        await Task.Delay(Timeout.InfiniteTimeSpan);
        return;
    case var spawnMode when spawnMode.StartsWith("__spawn__|", StringComparison.Ordinal):
        var pidPath = spawnMode["__spawn__|".Length..];
        using (var child = Process.Start(new ProcessStartInfo
        {
            FileName = Environment.ProcessPath!,
            UseShellExecute = false,
            ArgumentList = { "child" }
        })!)
        {
            await File.WriteAllTextAsync(pidPath, child.Id.ToString());
            await Task.Delay(Timeout.InfiniteTimeSpan);
        }

        return;
    default:
        Console.WriteLine("""{"format":{"format_name":"test","duration":"1.0"},"streams":[]}""");
        Console.Error.Write(Convert.ToBase64String(Encoding.UTF8.GetBytes(mode)));
        return;
}
