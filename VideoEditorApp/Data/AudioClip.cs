namespace VideoEditorApp.Data
{
    public class AudioClip : TimelineClip 
    { 
        public AudioClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : base(mediaSource, startPosition, trimStart, trimDuration) {}
    }
}
