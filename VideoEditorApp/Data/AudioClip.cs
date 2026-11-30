namespace VideoEditorApp.Data
{
    internal class AudioClip : TimelineClip 
    { 
        AudioClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : base(mediaSource, startPosition, trimStart, trimDuration) {}
    }
}
