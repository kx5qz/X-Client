using System.Buffers;

namespace XClient.Integrations.Overlay
{
    public record FrameReading(double Fps, double FrameTime, double OnePercentLow, IReadOnlyList<double> Graph);

    public sealed class FrameTimes
    {
        public const int GraphPoints = 120;

        private static readonly long Window = TimeSpan.FromSeconds(30).Ticks;
        private static readonly long GraphWindow = TimeSpan.FromSeconds(10).Ticks;
        private static readonly long FpsWindow = TimeSpan.FromSeconds(1).Ticks;
        private static readonly long Timeout = TimeSpan.FromSeconds(3).Ticks;

        private static readonly long SettleTime = TimeSpan.FromMilliseconds(250).Ticks;

        private readonly List<long> _frames = new();
        private int _start;
        private long _taken;
        private long _ignoreBefore;

        private long Last => _frames[^1];

        public void Restart(DateTime now)
        {
            lock (_frames)
            {
                _frames.Clear();
                _start = 0;
                _ignoreBefore = now.Ticks;
            }
        }

        public void Add(DateTime time)
        {
            lock (_frames)
            {
                long frame = time.Ticks;
                int index = _frames.Count;

                if (frame < _ignoreBefore)
                    return;

                while (index > _start && _frames[index - 1] > frame)
                    index--;

                _frames.Insert(index, frame);

                while (Last - _frames[_start] > Window)
                    _start++;

                if (_start >= 4096)
                {
                    _frames.RemoveRange(0, _start);
                    _start = 0;
                }
            }
        }

        public bool IsActive(DateTime now)
        {
            lock (_frames)
                return _frames.Count - _start >= 2 && now.Ticks - Last <= Timeout;
        }

        public FrameReading? Read(DateTime now)
        {
            long[] frames;
            int count;

            lock (_frames)
            {
                if (!IsActive(now))
                    return null;

                count = _frames.Count - _start;
                frames = ArrayPool<long>.Shared.Rent(count);
                _frames.CopyTo(_start, frames, 0, count);
            }

            try
            {
                var recent = frames.AsSpan(0, count);

                int first = count - 2;

                while (first > 0 && recent[^1] - recent[first - 1] <= FpsWindow)
                    first--;

                long elapsed = recent[^1] - recent[first];

                if (elapsed <= 0)
                    return null;

                double fps = (count - 1 - first) * (double)TimeSpan.TicksPerSecond / elapsed;

                return new FrameReading(fps, 1000 / fps, GetLow(recent, 0.01), GetGraph(recent));
            }
            finally
            {
                ArrayPool<long>.Shared.Return(frames);
            }
        }

        public IReadOnlyList<double> Take()
        {
            var times = new List<double>();

            lock (_frames)
            {
                if (_frames.Count == 0)
                    return times;

                long settled = Last - SettleTime;
                int index = _frames.Count;

                while (index > _start + 1 && _frames[index - 1] > _taken)
                    index--;

                for (; index < _frames.Count && _frames[index] <= settled; index++)
                    times.Add(ToMilliseconds(_frames[index] - _frames[index - 1]));

                _taken = Math.Max(_taken, settled);
            }

            return times;
        }

        private static double GetLow(ReadOnlySpan<long> frames, double share)
        {
            int count = frames.Length - 1;
            long[] times = ArrayPool<long>.Shared.Rent(count);

            try
            {
                for (int i = 0; i < count; i++)
                    times[i] = frames[i + 1] - frames[i];

                Array.Sort(times, 0, count);

                int slowest = Math.Max(1, (int)(count * share));
                long total = 0;

                for (int i = count - slowest; i < count; i++)
                    total += times[i];

                return total > 0 ? slowest * (double)TimeSpan.TicksPerSecond / total : 0;
            }
            finally
            {
                ArrayPool<long>.Shared.Return(times);
            }
        }

        private static double[] GetGraph(ReadOnlySpan<long> frames)
        {
            var graph = new double[GraphPoints];
            long origin = frames[^1] - GraphWindow;
            long step = GraphWindow / GraphPoints;

            for (int i = frames.Length - 1; i > 0 && frames[i] > origin; i--)
            {
                double time = ToMilliseconds(frames[i] - frames[i - 1]);

                int from = (int)Math.Max((frames[i - 1] - origin) / step, 0);
                int to = (int)Math.Min((frames[i] - origin - 1) / step, GraphPoints - 1);

                for (int point = from; point <= to; point++)
                    graph[point] = Math.Max(graph[point], time);
            }

            return graph;
        }

        private static double ToMilliseconds(long ticks) => (double)ticks / TimeSpan.TicksPerMillisecond;
    }
}
