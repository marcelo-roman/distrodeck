namespace Distrodeck.Application.Terminals;

public sealed class TerminalTranscript(int capacity = 1 << 20)
{
    private readonly Lock _lock = new();
    private byte[] _buffer = new byte[Math.Min(capacity, 4096)];
    private int _length;
    private long _dropped;

    public void Append(ReadOnlySpan<byte> data)
    {
        lock (_lock)
        {
            if (data.Length > capacity)
            {
                _dropped += _length + data.Length - capacity;
                _length = 0;
                data = data[^capacity..];
            }

            MakeRoom(data.Length);
            data.CopyTo(_buffer.AsSpan(_length));
            _length += data.Length;
        }
    }

    public (byte[] Data, bool Skipped) Read(ref long position, int maximum = int.MaxValue)
    {
        lock (_lock)
        {
            var skipped = position < _dropped;
            var start = skipped ? FindLineStart() : (int)(position - _dropped);
            var data = _buffer.AsSpan(start, Math.Min(maximum, _length - start)).ToArray();
            position = _dropped + start + data.Length;
            return (data, skipped);
        }
    }

    private void MakeRoom(int size)
    {
        if (_length + size > capacity)
        {
            var excess = Math.Min(_length, Math.Max(_length + size - capacity, capacity / 2));
            _buffer.AsSpan(excess, _length - excess).CopyTo(_buffer);
            _length -= excess;
            _dropped += excess;
        }

        if (_length + size > _buffer.Length) Array.Resize(ref _buffer, Math.Min(capacity, Math.Max(_length + size, _buffer.Length * 2)));
    }

    private int FindLineStart()
    {
        var newLine = _buffer.AsSpan(0, _length).IndexOf((byte)'\n');
        return newLine < 0 ? 0 : newLine + 1;
    }
}
