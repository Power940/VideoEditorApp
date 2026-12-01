namespace VideoEditorApp.Data
{
    internal class TimelineTrack
    {
        public List<TimelineClip> TimelineClips { get; set; } = [];
        private bool IsVideo { get; set; }

        public TimelineTrack (bool isVideo)
        {
            IsVideo = isVideo;
        }

        public override string ToString()
        {
            return $"Clips: {TimelineClips?.Count}, isVideoTrack: {IsVideo}";
        }
    }
}
