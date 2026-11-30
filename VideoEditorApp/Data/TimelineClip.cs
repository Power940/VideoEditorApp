using FFMpegCore;
using Microsoft.Extensions.Options;

namespace VideoEditorApp.Data
{
    internal class TimelineClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration)
    {
        private MediaFile MediaSource { get; set; } = mediaSource;
        private TimeSpan StartPosition { get; set; } = startPosition;
        private TimeSpan EndPosition { get; set; } = startPosition + trimDuration;
        private TimeSpan TrimStart { get; set; } = trimStart;
        private TimeSpan TrimDuration { get; set; } = trimDuration;

        public override string ToString()
        {
            return $"Media Source: {MediaSource}, Start: {StartPosition}, End: {EndPosition}";
        }
    }
}
