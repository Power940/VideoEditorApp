namespace VideoEditorApp.Data
{
    public class VideoClip : TimelineClip
    {
        public VideoClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : base(mediaSource, startPosition, trimStart, trimDuration) {}
    }
}
