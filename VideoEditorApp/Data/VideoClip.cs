namespace VideoEditorApp.Data
{
    public class VideoClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : TimelineClip(mediaSource, startPosition, trimStart, trimDuration)
    {
        public Rect SrcCrop { get; set; } = new Rect(0.0f, 0.0f, 1.0f, 1.0f);
        public Rect DesCrop { get; set; } = new Rect(0.0f, 0.0f, 1.0f, 1.0f);
    }
}
