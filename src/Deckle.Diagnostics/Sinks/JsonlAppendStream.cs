namespace Deckle.Diagnostics;

internal static class JsonlAppendStream
{
    public static FileStream Open(string path)
    {
        bool endsMidRow = EndsMidRow(path);

        var stream = new FileStream(
            path,
            FileMode.Append,
            FileAccess.Write,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        if (endsMidRow)
        {
            stream.WriteByte((byte)'\n');
            stream.Flush();
        }

        return stream;
    }

    private static bool EndsMidRow(string path)
    {
        try
        {
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (probe.Length == 0) return false;

            probe.Seek(-1, SeekOrigin.End);
            return probe.ReadByte() != '\n';
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }
}
