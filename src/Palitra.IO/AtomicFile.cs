namespace Palitra.IO;

internal static class AtomicFile
{
    /// <summary>
    /// Writes to a temporary file beside the target and renames it over the target, so a
    /// failure leaves the old file as it was.
    /// </summary>
    public static void Write(string path, Action<Stream> write)
    {
        var file = new FileInfo(Path.GetFullPath(path));
        var target = file.LinkTarget is null ? file.FullName : file.ResolveLinkTarget(returnFinalTarget: true)!.FullName;
        // Renaming would replace a read-only file, so refuse before writing anything.
        if (File.Exists(target) && File.GetAttributes(target).HasFlag(FileAttributes.ReadOnly))
            throw new UnauthorizedAccessException(
                $"{Path.GetFileName(path)} is read-only. Save under another name, or allow writing to the file first.");

        // Without the target's name, so that any legal name can be saved.
        var temporary = Path.Combine(Path.GetDirectoryName(target)!, $".{Path.GetRandomFileName()}.tmp");
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        UnixFileMode? mode = null;
        if (!OperatingSystem.IsWindows() && File.Exists(target))
        {
            mode = File.GetUnixFileMode(target);
            // Set at creation, so the content is never readable by more users than before.
            options.UnixCreateMode = mode;
        }

        try
        {
            using (var stream = new FileStream(temporary, options))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            // The umask can remove bits at creation, so set the mode again.
            if (!OperatingSystem.IsWindows() && mode is { } exact) File.SetUnixFileMode(temporary, exact);
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
