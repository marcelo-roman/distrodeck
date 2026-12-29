using System.Buffers.Binary;
using System.IO.Compression;
using System.IO.Hashing;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Errors;

namespace Distrodeck.Infrastructure.Machine;

internal sealed class BackupFiles : IBackupFiles
{
    private const int TarBlockSize = 512, TarMagicOffset = 257, BufferSize = 1 << 20, LongestPadding = 1 << 16;
    private static readonly string[] Extensions = [".gz", ".tar", ".vhdx"];

    public IReadOnlyList<BackupFile> List(string folder)
    {
        var directory = new DirectoryInfo(folder);
        return directory.Exists
            ? [.. directory.EnumerateFiles().Where(f => Extensions.Contains(f.Extension.ToLowerInvariant()) && !f.Name.StartsWith("partial-", StringComparison.Ordinal))
                .Select(f => new BackupFile(f.FullName, f.Length, f.LastWriteTime))]
            : [];
    }

    public void Delete(string path) => File.Delete(path);

    // GZipStream alone accepts files cut in half.
    public Task VerifyAsync(string path) => Task.Run(() => Verify(path));

    private static void Verify(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
            var ending = ReadEnding(file);
            var (checksum, length) = ReadArchive(file);
            if (!ending.AsSpan().EndsWith(BuildTrailer(checksum, length))) throw new DamagedBackupException();
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            throw new DamagedBackupException();
        }
    }

    private static (uint Checksum, long Length) ReadArchive(FileStream file)
    {
        using var archive = new GZipStream(file, CompressionMode.Decompress);
        var checksum = new Crc32();
        var buffer = new byte[BufferSize];
        var read = archive.ReadAtLeast(buffer, TarBlockSize);
        if (!buffer.AsSpan(TarMagicOffset, 5).SequenceEqual("ustar"u8)) throw new DamagedBackupException();

        long total = 0;
        for (; read > 0; read = archive.Read(buffer))
        {
            checksum.Append(buffer.AsSpan(0, read));
            total += read;
        }

        return (checksum.GetCurrentHashAsUInt32(), total);
    }

    private static byte[] ReadEnding(FileStream file)
    {
        var ending = new byte[Math.Min(file.Length, LongestPadding)];
        file.Seek(-ending.Length, SeekOrigin.End);
        file.ReadExactly(ending);
        file.Position = 0;
        return ending.AsSpan().TrimEnd((byte)0).ToArray();
    }

    private static ReadOnlySpan<byte> BuildTrailer(uint checksum, long length)
    {
        var trailer = new byte[2 * sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(trailer, checksum);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(sizeof(uint)), unchecked((uint)length));
        return trailer.AsSpan().TrimEnd((byte)0);
    }
}
