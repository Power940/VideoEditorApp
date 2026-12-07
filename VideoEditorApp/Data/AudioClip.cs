namespace VideoEditorApp.Data
{
    public class AudioClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : TimelineClip(mediaSource, startPosition, trimStart, trimDuration) 
    {
        public float Volume { get; set => field = Math.Clamp(value, 0.0f, 1.0f); } = 1.0f;
        public bool IsMuted { get; set; } = false;
    }
}
