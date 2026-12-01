namespace VideoEditorApp.Data
{
    internal class TimelineClip
    {
        private MediaFile MediaSource { get; set; }
        private TimeSpan StartPosition { get; set; }
        private TimeSpan EndPosition { get; set; }
        private TimeSpan TrimStart { get; set; }
        private TimeSpan TrimDuration { get; set; }

        public TimelineClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration)
        {
            MediaSource = mediaSource;
            StartPosition = startPosition;
            TrimStart = trimStart;
            TrimDuration = trimDuration;

            EndPosition = StartPosition + TrimDuration;
        }

        public override string ToString()
        {
            return $"Media Source: {MediaSource}, Start: {StartPosition}, End: {EndPosition}";
        }
    }
}
