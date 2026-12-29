namespace Distrodeck.Infrastructure.Wsl;

// Keeps the readings from weighing on WSL: few run at a time, and equal ones asked for together become one.
internal sealed class ReadingQueue(int limit)
{
    private readonly SemaphoreSlim _slots = new(limit);
    private readonly Dictionary<string, Task<string>> _readings = [];

    public Task<string> RunAsync(string key, Func<Task<string>> read)
    {
        lock (_readings)
        {
            if (_readings.TryGetValue(key, out var reading) && !reading.IsCompleted) return reading;
            return _readings[key] = ReadAsync(key, read);
        }
    }

    private async Task<string> ReadAsync(string key, Func<Task<string>> read)
    {
        await _slots.WaitAsync();
        try
        {
            return await read();
        }
        finally
        {
            _slots.Release();
            lock (_readings) _readings.Remove(key);
        }
    }
}
