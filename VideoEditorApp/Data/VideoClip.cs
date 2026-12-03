namespace VideoEditorApp.Data
{
    public class VideoClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : TimelineClip(mediaSource, startPosition, trimStart, trimDuration)
    {
        public Rect Crop { get; set; } = new Rect(0.0f, 0.0f, 1.0f, 1.0f);
    }
}
