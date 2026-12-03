namespace VideoEditorApp.Data
{
    public class TimelineClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration)
    {
        public MediaFile MediaSource { get; set; } = mediaSource;
        public TimeSpan StartPosition { get; set; } = startPosition;
        public TimeSpan EndPosition { get; set; } = startPosition + trimDuration;
        public TimeSpan TrimStart { get; set; } = trimStart;
        public TimeSpan TrimDuration { get; set; } = trimDuration;

        public override string ToString()
        {
            return $"Media Source: {MediaSource}, Start: {StartPosition}, End: {EndPosition}";
        }
    }
}
