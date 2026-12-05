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
    }

    public static class TimelineRenderer
    {
        private const int OUTPUT_WIDTH = 1280;
        private const int OUTPUT_HEIGHT = 720;
        private const int OUTPUT_FPS = 48;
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



        public static async Task CreatePreviewVideoAsync(TimelineTrack[] timelineTracks, IProgress<double>? progress = null)
        {
            List<string> inputFiles = [];
            List<VideoItem> videoItems = [];
            List<AudioItem> audioItems = [];
            TimelineTrack[] videoTracks = [.. timelineTracks.Where(t => t.IsVideo)];
            TimelineTrack[] audioTracks = [.. timelineTracks.Where(t => !t.IsVideo)];
            int inputFileCount = 0;



            // add clips from all tracks to inputFiles, videoItems, audioItems
            for (int trackIndex = 0; trackIndex < videoTracks.Length; trackIndex++)
            {
                foreach (VideoClip clip in videoTracks[trackIndex].TimelineClips)
                {
                    inputFiles.Add(clip.MediaSource.FileName);

                    videoItems.Add(new VideoItem
                    {
                        Clip = clip,
                        InputIndex = inputFileCount++,
                        TrackIndex = trackIndex
                    });
                }
            }
            foreach (TimelineTrack track in audioTracks)
            {
                foreach (AudioClip clip in track.TimelineClips)
                {
                    inputFiles.Add(clip.MediaSource.FileName);

                    audioItems.Add(new AudioItem
                    {
                        Clip = clip,
                        InputIndex = inputFileCount++
                    });
                }
            }
            if (inputFiles.Count == 0) { throw new InvalidOperationException("The timeline contains no media."); }



            // Get total duration of the final video
            double duration = 0;
            foreach (VideoItem item in videoItems)
            {
                duration = Math.Max(duration, item.Clip.EndPosition.TotalSeconds);
            }
            foreach (AudioItem item in audioItems)
            {
                duration = Math.Max(duration, item.Clip.EndPosition.TotalSeconds);
            }
            if (duration <= 0) { throw new InvalidOperationException("Invalid timeline duration."); }



            // Generate the complete FFmpeg filter graph.
            string filterGraph = BuildFilterGraph(videoItems, audioItems, duration);
            // Create the FFmpeg command.
            var arguments = FFMpegArguments.FromFileInput(inputFiles[0]);



            // Add the remaining input files.
            for (int i = 1; i < inputFiles.Count; i++)
            {
                arguments = arguments.AddFileInput(inputFiles[i]);
            }



            // FFmpeg final command setup
            var processor = arguments.OutputToFile(Path.Combine(FileHelper.GetProxyDirectory(), "preview.mp4"), options =>
                {
                    options
                        .WithCustomArgument($"-filter_complex \"{filterGraph}\"")
                        .WithMap("[vout]")
                        .WithVideoCodec(VideoCodec.LibX264)
                        .WithCustomArgument("-vf scale=-2:720 -g 1 -bf 0")
                        .WithSpeedPreset(EncoderPreset.UltraFast)
                        .WithConstantRateFactor(18)
                        .WithPixelFormat("yuv420p")
                        .ForceFormat("mp4")
                        .WithCustomArgument("-r " + OUTPUT_FPS)
                        .WithCustomArgument("-t " + GeneralHelper.FloatPoint8(duration));
                    if (audioItems.Count > 0)
                    {
                        options
                            .WithMap("[aout]")
                            .WithAudioCodec("pcm_s16le")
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
        private static string BuildFilterGraph(List<VideoItem> videoItems, List<AudioItem> audioItems, double duration)
        {
            List<string> filters = [];

            BuildVideoGraph(filters, videoItems, duration);
            BuildAudioGraph(filters, audioItems, duration);

            return string.Join(";", filters);
        }



        // video part of BuildFilterGraph
        private static void BuildVideoGraph(List<string> filters, List<VideoItem> videoItems, double duration)
        {
            // Create a black background for the entire timeline.
            filters.Add($"color=c=black:s={OUTPUT_WIDTH}x{OUTPUT_HEIGHT}:r={OUTPUT_FPS}:d={GeneralHelper.FloatPoint8(duration)}[vbase]");
            string currentVideo = "vbase";
            int clipIndex = 0;


            for (int trackIndex = 2; trackIndex >= 0; trackIndex--)
            {
                foreach (VideoItem item in videoItems.Where(v => v.TrackIndex == trackIndex))
                {
                    VideoClip clip = item.Clip;
                    if (clip.TrimDuration.TotalSeconds <= 0) { continue; }

                    double cropX = Math.Clamp(clip.Crop.X, 0, 0.99999);
                    double cropY = Math.Clamp(clip.Crop.Y, 0, 0.99999);
                    double cropW = Math.Clamp(clip.Crop.Width, 0.001, 1 - cropX);
                    double cropH = Math.Clamp(clip.Crop.Height, 0.001, 1 - cropY);
                    string clipLabel = $"vclip{clipIndex}";
                    string outputLabel = $"vcomp{clipIndex}";

                    // Extract, crop, position and normalize the clip.
                    filters.Add($"[{item.InputIndex}:v:0]trim=start={GeneralHelper.FloatPoint8(clip.TrimStart.TotalSeconds)}:duration={GeneralHelper.FloatPoint8(clip.TrimDuration.TotalSeconds)},setpts=PTS-STARTPTS+{GeneralHelper.FloatPoint8(clip.StartPosition.TotalSeconds)}/TB,crop=trunc(iw*{GeneralHelper.FloatPoint8(cropW)}/2)*2:trunc(ih*{GeneralHelper.FloatPoint8(cropH)}/2)*2:trunc(iw*{GeneralHelper.FloatPoint8(cropX)}/2)*2:trunc(ih*{GeneralHelper.FloatPoint8(cropY)}/2)*2,scale={OUTPUT_WIDTH}:{OUTPUT_HEIGHT},setsar=1,fps={OUTPUT_FPS}[{clipLabel}]");
                    // Composite this clip over the current video.
                    filters.Add($"[{currentVideo}][{clipLabel}]overlay=0:0:eof_action=pass:repeatlast=0:enable='between(t,{GeneralHelper.FloatPoint8(clip.StartPosition.TotalSeconds)},{GeneralHelper.FloatPoint8(clip.EndPosition.TotalSeconds)})'[{outputLabel}]");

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
                audioLabels.Add($"[aclip{clipIndex}]");

                clipIndex++;
            }
            if (audioLabels.Count == 0) { return; }

            string mixInputs = string.Join("", audioLabels);

            filters.Add($"{mixInputs}amix=inputs={audioLabels.Count}:duration=longest:dropout_transition=0:normalize=0,apad,atrim=duration={GeneralHelper.FloatPoint8(duration)}[aout]");
        }
    }
}