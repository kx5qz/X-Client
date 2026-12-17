namespace XClient.Integrations.Overlay
{
    public sealed class FrameHistogram
    {
        private const int StepsPerMillisecond = 20;
        private const int LongestTime = 1000;

        private readonly int[] _counts = new int[LongestTime * StepsPerMillisecond + 1];

        public int Frames { get; private set; }

        public double Seconds { get; private set; }

        public double AverageFps => Seconds > 0 ? Frames / Seconds : 0;

        public void Add(double milliseconds)
        {
            milliseconds = Math.Clamp(milliseconds, 0, LongestTime);

            _counts[(int)Math.Round(milliseconds * StepsPerMillisecond)]++;

            Frames++;
            Seconds += milliseconds / 1000;
        }

        public double GetLow(double share)
        {
            if (Frames == 0)
                return 0;

            int slowest = Math.Max(1, (int)(Frames * share));
            int left = slowest;
            double total = 0;

            for (int i = _counts.Length - 1; i >= 0 && left > 0; i--)
            {
                int count = Math.Min(left, _counts[i]);

                total += (double)count * i / StepsPerMillisecond;
                left -= count;
            }

            return total > 0 ? 1000 * slowest / total : 0;
        }
    }
}
