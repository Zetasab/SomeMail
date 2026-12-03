namespace SomeMail.Services;

public static class Log
{
    private const long MaxFileBytes = 1024 * 1024;
    private static readonly Lock Gate = new();

    public static void Error(string context, Exception exception)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.Root);
                var file = new FileInfo(AppPaths.LogFile);
                if (file.Exists && file.Length > MaxFileBytes)
                {
                    file.Delete();
                }

                File.AppendAllText(AppPaths.LogFile, $"{DateTime.Now:O} [{context}] {exception}{Environment.NewLine}");
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
