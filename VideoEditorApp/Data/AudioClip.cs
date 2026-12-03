namespace VideoEditorApp.Data
{
    public class AudioClip(MediaFile mediaSource, TimeSpan startPosition, TimeSpan trimStart, TimeSpan trimDuration) : TimelineClip(mediaSource, startPosition, trimStart, trimDuration) 
    {
        public string? FilePath { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan Duration { get; set; }



        /// <summary>
        /// [ObservableProperty]
        /// </summary>
        private float _volume = 1.0f;

        public float Volume
        {
            get => _volume;
            set => _volume = Math.Clamp(value, 0.0f, 1.0f);
        }
    }
}
