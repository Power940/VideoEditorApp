
namespace VideoEditorApp.Data
{
    public class TimelineClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration)
    {
        public MediaFile MediaSource { get; } = mediaSource;
        public TimeSpan StartPosition { get; private set; } = startPosition;
        public TimeSpan TrimStart { get; private set; } = trimStart;
        public TimeSpan TrimDuration { get; private set; } = trimDuration;
        public TimeSpan EndPosition => StartPosition + TrimDuration;
        public TimeSpan TrimEnd => MediaSource.FileDuration - TrimStart - TrimDuration;


        public bool TrySetTrimStart(TimeSpan newValue)
        {
            TimeSpan newDuration = MediaSource.FileDuration - newValue - TrimEnd;

            if (newValue < TimeSpan.Zero || newDuration <= TimeSpan.Zero) { return false; }

            TrimStart = newValue;
            TrimDuration = newDuration;

            return true;
        }

        public bool TrySetTrimEnd(TimeSpan newValue)
        {
            TimeSpan newDuration = MediaSource.FileDuration - TrimStart - newValue;

            if (newValue < TimeSpan.Zero || newDuration <= TimeSpan.Zero) { return false; }

            TrimDuration = newDuration;

            return true;
        }

        public bool TrySetStartPosition(TimeSpan newValue)
        {
            if (newValue < TimeSpan.Zero) { return false; }

            StartPosition = newValue;

            return true;
        }

        public bool TrySetEndPosition(TimeSpan newValue)
        {
            TimeSpan newStart = newValue - TrimDuration;

            if (newValue < TimeSpan.Zero || newStart < TimeSpan.Zero) { return false; }

            StartPosition = newStart;

            return true;
        }


        public override string ToString()
        {
            return $"Media Source: {MediaSource}, Start: {StartPosition}, End: {EndPosition}";
        }
    }
}
