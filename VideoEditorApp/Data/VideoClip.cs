namespace VideoEditorApp.Data
{
    internal class VideoClip : TimelineClip
    {
        VideoClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : base(mediaSource, startPosition, trimStart, trimDuration) {}
    }
}
