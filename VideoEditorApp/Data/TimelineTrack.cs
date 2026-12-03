namespace VideoEditorApp.Data
{
    public class TimelineTrack(bool isVideo)
    {
        public List<TimelineClip> TimelineClips { get; set; } = [];
        public bool IsVideo { get; set; } = isVideo;

        public override string ToString()
        {
            return $"Clips: {TimelineClips.Count}, isVideoTrack: {IsVideo}";
        }
    }
}
