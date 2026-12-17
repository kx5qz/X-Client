namespace XClient.Utility
{
    public class TransferSpeed
    {
        private const int Window = 3000;
        private const int ShortestSpan = 500;

        private readonly Queue<(long Time, long Bytes)> _samples = new();

        public double? Update(long totalBytes, long time)
        {
            lock (_samples)
            {
                _samples.Enqueue((time, totalBytes));

                while (time - _samples.Peek().Time > Window)
                    _samples.Dequeue();

                var oldest = _samples.Peek();
                long span = time - oldest.Time;

                if (span < ShortestSpan || totalBytes <= oldest.Bytes)
                    return null;

                return (totalBytes - oldest.Bytes) * 1000d / span;
            }
        }
    }
}
