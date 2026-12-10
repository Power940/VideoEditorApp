using FFMpegCore;
using FFMpegCore.Enums;
using VideoEditorApp.Data;


namespace VideoEditorApp.Helper
{
    public static class FFmpegHelper
    {
        public static (int? width, int? height) GetResolution(string filePath)
        {
            VideoStream? videoStream = FFProbe.Analyse(filePath).PrimaryVideoStream;

            if (videoStream != null)
            {
                return (videoStream.Width, videoStream.Height);
            }

            return (null, null);
        }

        public static TimeSpan GetDuration(string filePath)
        {
            return FFProbe.Analyse(filePath).Duration;
        }

        public static IMediaAnalysis GetRawVideoAudioData(string filePath)
        {
            return FFProbe.Analyse(filePath);
        }

        public static async Task Create720pSplitVideoAudioAsync(string inputPath, string? videoProxyPath, string? audioProxyPath)
        {
            List<Task> tasks = [];

            if (videoProxyPath is not null)
            {
                var videoTask = FFMpegArguments
                    .FromFileInput(inputPath)
                    .OutputToFile(videoProxyPath, overwrite: true, options => options
                        .DisableAudio()
                        .WithVideoCodec(VideoCodec.LibX264)
                        .WithCustomArgument("-vf scale=-2:720 -g 1 -bf 0")
                        .WithSpeedPreset(EncoderPreset.UltraFast)
                        .WithConstantRateFactor(18)
                        .WithPixelFormat("yuv420p")
                        .ForceFormat("mp4"))
                    .ProcessAsynchronously();

                tasks.Add(videoTask);
            }

            if (audioProxyPath is not null)
            {
                var audioTask = FFMpegArguments
                    .FromFileInput(inputPath)
                    .OutputToFile(audioProxyPath, overwrite: true, options => options
                        .DisableVideo()
                        .WithAudioCodec("pcm_s16le")
                        .WithAudioSamplingRate(48000)
                        .ForceFormat("wav"))
                    .ProcessAsynchronously();

                tasks.Add(audioTask);
            }

            if (tasks.Count == 0)
            {
                return;
            }

            await Task.WhenAll(tasks);
        }

        public static void CopyVideoRemoveAudioAsync(string inputPath, string videoProxyPath)
        {
            FFMpeg.RemoveAudio(inputPath, videoProxyPath).ProcessSynchronously();
        }
    }

    public static class FFmpegTimelineRenderer
    {
        private const int AUDIO_SAMPLE_RATE = 48000;



        private class VideoItem
        {
            public required VideoClip Clip { get; init; }
            public required int InputIndex { get; init; }
            public required int TrackIndex { get; init; }
        }
        private class AudioItem
        {
            public required AudioClip Clip { get; init; }
            public required int InputIndex { get; init; }
        }



        public static async Task CreateVideoAsync(TimelineTrack[] timelineTracks, IProgress<double>? progress, int width = 1280, int height = 720, int fps = 60, bool useOriginalClips = false, string? outputPath = null)
        {
            List<string> inputFiles = [];
            List<VideoItem> videoItems = [];
            List<AudioItem> audioItems = [];
            TimelineTrack[] videoTracks = [.. timelineTracks.Where(t => t.IsVideo)];
            TimelineTrack[] audioTracks = [.. timelineTracks.Where(t => !t.IsVideo)];
            int inputFileCount = 0;
            double duration = 0;



            // add clips from all tracks to inputFiles, videoItems, audioItems, and set the duration
            for (int trackIndex = 0; trackIndex < videoTracks.Length; trackIndex++)
            {
                foreach (VideoClip clip in videoTracks[trackIndex].TimelineClips)
                {
                    if (useOriginalClips)
                    {
                        var originalFiles = Directory.GetFiles(clip.MediaSource.FolderPath, "original.*");
                        if (originalFiles.Length == 0) { throw new FileNotFoundException("Original clip not found."); }
                        inputFiles.Add(originalFiles[0]);
                    }
                    else
                    {
                        inputFiles.Add(Path.Combine(clip.MediaSource.FolderPath, "clip.mp4"));
                    }

                    videoItems.Add(new VideoItem
                    {
                        Clip = clip,
                        InputIndex = inputFileCount++,
                        TrackIndex = trackIndex
                    });

                    duration = Math.Max(duration, clip.EndPosition.TotalSeconds);
                }
            }
            foreach (TimelineTrack track in audioTracks)
            {
                foreach (AudioClip clip in track.TimelineClips)
                {
                    if (clip.IsMuted || clip.Volume == 0.0f) { continue; }

                    inputFiles.Add(Path.Combine(clip.MediaSource.FolderPath, "clip.wav"));

                    audioItems.Add(new AudioItem
                    {
                        Clip = clip,
                        InputIndex = inputFileCount++
                    });

                    duration = Math.Max(duration, clip.EndPosition.TotalSeconds);
                }
            }
            if (inputFiles.Count == 0) { throw new InvalidOperationException("The timeline contains no media."); }
            if (duration <= 0) { throw new InvalidOperationException("Invalid timeline duration."); }



            // Create the FFmpeg command.
            var arguments = FFMpegArguments.FromFileInput(inputFiles[0]);
            for (int i = 1; i < inputFiles.Count; i++) { arguments = arguments.AddFileInput(inputFiles[i]); }



            // FFmpeg final command setup
            var processor = arguments.OutputToFile(outputPath is not null ? outputPath : Path.Combine(FileHelper.GetProxyDirectory(), "preview.mp4"), options =>
                {
                    options
                        .WithCustomArgument($"-filter_complex \"{BuildFilterGraph(videoItems, audioItems, duration, width, height, fps)}\"")
                        .WithMap("[vout]")
                        .WithVideoCodec(VideoCodec.LibX264)
                        .WithSpeedPreset(EncoderPreset.UltraFast)
                        .WithConstantRateFactor(18)
                        .ForceFormat("mp4")
                        .WithCustomArgument("-t " + GeneralHelper.FloatPoint8(duration));
                    if (audioItems.Count > 0)
                    {
                        options
                            .WithMap("[aout]")
                            .WithAudioCodec(AudioCodec.Aac)
                            .WithAudioBitrate(192)
                            .WithAudioSamplingRate(48000);
                    }
                    options.WithFastStart();
                })
                .NotifyOnPercentageProgress(percent => progress?.Report(percent), TimeSpan.FromSeconds(duration));



            // start processing and result handling
            var result = await processor.ProcessAsynchronously(false);
            if (!result.Success) { throw new InvalidOperationException("FFmpeg rendering failed:\n" + result.StandardError); }
        }



        // makes the complete filter_complex string.
        private static string BuildFilterGraph(List<VideoItem> videoItems, List<AudioItem> audioItems, double duration, int width, int height, int fps)
        {
            List<string> filters = [];

            BuildVideoGraph(filters, videoItems, duration, width, height, fps);
            BuildAudioGraph(filters, audioItems, duration);

            return string.Join(";", filters);
        }



        // video part of BuildFilterGraph
        private static void BuildVideoGraph(List<string> filters, List<VideoItem> videoItems, double duration, int width, int height, int fps)
        {
            // Create a black background for the entire timeline.
            filters.Add($"color=c=black:s={width}x{height}:r={fps}:d={GeneralHelper.FloatPoint8(duration)}[vbase]");
            string currentVideo = "vbase";
            int clipIndex = 0;


            for (int trackIndex = 2; trackIndex >= 0; trackIndex--)
            {
                foreach (VideoItem item in videoItems.Where(v => v.TrackIndex == trackIndex))
                {
                    VideoClip clip = item.Clip;
                    if (clip.TrimDuration.TotalSeconds <= 0) { continue; }

                    double srcX = Math.Clamp(clip.SrcCrop.X, 0.0, 0.99999);
                    double srcY = Math.Clamp(clip.SrcCrop.Y, 0.0, 0.99999);
                    double srcW = Math.Clamp(clip.SrcCrop.Width, 0.0, 1.0);
                    double srcH = Math.Clamp(clip.SrcCrop.Height, 0.0, 1.0);
                    double srcWidth = Math.Max(0.001, 1.0 - srcX - srcW);
                    double srcHeight = Math.Max(0.001, 1.0 - srcY - srcH);

                    double desX = Math.Clamp(clip.DesCrop.X, 0.0, 0.99999);
                    double desY = Math.Clamp(clip.DesCrop.Y, 0.0, 0.99999);
                    double desW = Math.Clamp(clip.DesCrop.Width, 0.0, 1.0);
                    double desH = Math.Clamp(clip.DesCrop.Height, 0.0, 1.0);
                    int destX = (int)(width * desX);
                    int destY = (int)(height * desY);
                    int destWidth = Math.Max(2, (int)(width * (1.0 - desX - desW)));
                    int destHeight = Math.Max(2, (int)(height * (1.0 - desY - desH)));

                    string clipLabel = $"vclip{clipIndex}";
                    string outputLabel = $"vcomp{clipIndex}";

                    filters.Add($"[{item.InputIndex}:v:0]trim=start={GeneralHelper.FloatPoint8(clip.TrimStart.TotalSeconds)}:duration={GeneralHelper.FloatPoint8(clip.TrimDuration.TotalSeconds)},setpts=PTS-STARTPTS+{GeneralHelper.FloatPoint8(clip.StartPosition.TotalSeconds)}/TB,crop=trunc(iw*{GeneralHelper.FloatPoint8(srcWidth)}/2)*2:trunc(ih*{GeneralHelper.FloatPoint8(srcHeight)}/2)*2:trunc(iw*{GeneralHelper.FloatPoint8(srcX)}/2)*2:trunc(ih*{GeneralHelper.FloatPoint8(srcY)}/2)*2,scale={destWidth}:{destHeight},setsar=1,fps={fps}[{clipLabel}]");
                    filters.Add($"[{currentVideo}][{clipLabel}]overlay={destX}:{destY}:eof_action=pass:repeatlast=0:enable='between(t,{GeneralHelper.FloatPoint8(clip.StartPosition.TotalSeconds)},{GeneralHelper.FloatPoint8(clip.EndPosition.TotalSeconds)})'[{outputLabel}]");

                    currentVideo = outputLabel;
                    clipIndex++;
                }
            }

            filters.Add($"[{currentVideo}]format=yuv420p[vout]");
        }



        // audio part of BuildFilterGraph
        private static void BuildAudioGraph(List<string> filters, List<AudioItem> audioItems, double duration)
        {
            if (audioItems.Count == 0) { return; }

            List<string> audioLabels = [];
            int clipIndex = 0;

            foreach (AudioItem item in audioItems)
            {
                AudioClip clip = item.Clip;
                if (clip.TrimDuration.TotalSeconds <= 0) { continue; }

                filters.Add($"[{item.InputIndex}:a:0]atrim=start={GeneralHelper.FloatPoint8(clip.TrimStart.TotalSeconds)}:duration={GeneralHelper.FloatPoint8(clip.TrimDuration.TotalSeconds)},asetpts=PTS-STARTPTS,aresample={AUDIO_SAMPLE_RATE},aformat=sample_fmts=fltp:channel_layouts=stereo,volume={GeneralHelper.FloatPoint8(clip.Volume)},adelay=delays={(long)Math.Round(clip.StartPosition.TotalMilliseconds)}:all=1[aclip{clipIndex}]");
                audioLabels.Add($"[aclip{clipIndex++}]");
            }
            if (audioLabels.Count == 0) { return; }

            string mixInputs = string.Join("", audioLabels);

            filters.Add($"{mixInputs}amix=inputs={audioLabels.Count}:duration=longest:dropout_transition=0:normalize=0,apad,atrim=duration={GeneralHelper.FloatPoint8(duration)}[aout]");
        }
    }
}