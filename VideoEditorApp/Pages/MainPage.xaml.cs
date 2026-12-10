// Third Party
using Gma.System.MouseKeyHook;

// MAUI / built-in C#
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using System.Collections.ObjectModel;
using WinKeys = System.Windows.Forms.Keys;

// Local Namesapces
using VideoEditorApp.Data;
using VideoEditorApp.Helper;


namespace VideoEditorApp
{
    public partial class MainPage : ContentPage
    {
        private static readonly Color clipNormalColor = Color.FromArgb("#FF777777");
        private static readonly Color clipDeactivateColor = Color.FromArgb("#FF222222");

        private readonly IKeyboardMouseEvents localHook = Hook.AppEvents();

        private readonly ObservableCollection<ImportedMediaItemDisplay> ImportedMedia = [];
        private TimelineTrack[] TimelineTracks = [new(true), new(true), new(true), new(false), new(false), new(false)];
        private readonly HashSet<WinKeys> HeldKeys = [];
        private readonly BoxView[] ticks = new BoxView[400];
        private readonly Border[] clips = new Border[150];
        private TimelineClip? selected;
        private readonly IProgress<double> FFmpegExportProgress;
        private (double, double) trackBounds;

        private TimeSpan trackStart = TimeSpan.Zero;
        private TimeSpan trackEnd = TimeSpan.FromMinutes(2);
        private TimeSpan timeRulerTickToTime = TimeSpan.FromSeconds(1);
        private TimeSpan playheadTimePosition = TimeSpan.Zero;

        private bool deleteImportsMode = false;
        private double playheadStartX;
        private bool draggingPlayhead;
        private bool updatingCropSlider = false;


        public MainPage()
        {
            InitializeComponent();
            ImportedMediaCollection_CV.ItemsSource = ImportedMedia;
            UpdateImportedMediaView();
            SubscribeMouseKeyHook();
            Timeline_AL.HandlerChanged += Timeline_AL_HandlerChanged;
            Timeline_AL.HandlerChanging += Timeline_AL_HandlerChanging;

            Crop_SourceX_S.ValueChanged += (s, e) => OnSilderValueChanged(Crop_SourceX_S, Crop_SourceW_S);
            Crop_SourceW_S.ValueChanged += (s, e) => OnSilderValueChanged(Crop_SourceW_S, Crop_SourceX_S);

            Crop_SourceY_S.ValueChanged += (s, e) => OnSilderValueChanged((Slider)s!, Crop_SourceH_S);
            Crop_SourceH_S.ValueChanged += (s, e) => OnSilderValueChanged((Slider)s!, Crop_SourceY_S);

            Crop_DestinationX_S.ValueChanged += (s, e) => OnSilderValueChanged((Slider)s!, Crop_DestinationW_S);
            Crop_DestinationW_S.ValueChanged += (s, e) => OnSilderValueChanged((Slider)s!, Crop_DestinationX_S);

            Crop_DestinationY_S.ValueChanged += (s, e) => OnSilderValueChanged((Slider)s!, Crop_DestinationH_S);
            Crop_DestinationH_S.ValueChanged += (s, e) => OnSilderValueChanged((Slider)s!, Crop_DestinationY_S);

            Rect temp = MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV);
            trackBounds = (temp.X, temp.Width);

            for (int i = 0; i < ticks.Length; i++)
            {
                ticks[i] = new BoxView
                {
                    IsVisible = false,
                    BackgroundColor = Color.FromArgb("#FF666666")
                };
                AbsoluteLayout.SetLayoutBounds(ticks[i], new RectF(0, 0, 2, 5));
                Timeline_AL.Add(ticks[i]);
            }
            TapGestureRecognizer tapGesture = new();
            DragGestureRecognizer dragGesture = new();
            tapGesture.Tapped += TimelineClip_Tapped;
            dragGesture.DragStarting += TimelineClip_DragStarting;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = new Border
                {
                    IsVisible = false,
                    Stroke = Colors.White,
                    StrokeThickness = 1,
                    BackgroundColor = clipNormalColor,
                    Content = new Image { Aspect = Aspect.AspectFill },
                    GestureRecognizers = { tapGesture, dragGesture }
                };
                AbsoluteLayout.SetLayoutFlags(clips[i], Microsoft.Maui.Layouts.AbsoluteLayoutFlags.YProportional | Microsoft.Maui.Layouts.AbsoluteLayoutFlags.HeightProportional);
                Timeline_AL.Add(clips[i]);
            }

            UpdateTimeRulerDisplay();

            FFmpegExportProgress = new Progress<double>(percentage =>
            {
                MainThread.BeginInvokeOnMainThread(() => { Progress_PB.Progress = percentage / 100.0; });
            });
        }


        #region MouseKeyHook
        public void SubscribeMouseKeyHook()
        {
            localHook.KeyDown += HookKeyDown;
            localHook.KeyUp += HookKeyUp;
        }

        public void UnsubscribeMouseKeyHook()
        {
            localHook.KeyDown -= HookKeyDown;
            localHook.KeyUp -= HookKeyUp;

            localHook.Dispose();
        }

        private async void OnKeyPress(WinKeys key)
        {
            switch (key)
            {
                case WinKeys.Space:
                    PlayPause_BTN_Pressed(null, EventArgs.Empty);
                    break;

                case WinKeys.H:
                    ToStart_BTN_Pressed(null, EventArgs.Empty);
                    break;

                case WinKeys.Left:
                    Back10_BTN_Pressed(null, EventArgs.Empty);
                    break;

                case WinKeys.Right:
                    Forward10_BTN_Pressed(null, EventArgs.Empty);
                    break;

                case WinKeys.L:
                    ToEnd_BTN_Pressed(null, EventArgs.Empty);
                    break;

                case WinKeys.R:
                    SpeedChange_BTN_Pressed(null, EventArgs.Empty);
                    break;

                case WinKeys.OemMinus:
                    ChangeTimelineZoom(-0.5f);
                    break;

                case WinKeys.Oemplus:
                    ChangeTimelineZoom(0.5f);
                    break;

                case WinKeys.Delete:
                    if (selected is not null)
                    {
                        foreach (TimelineTrack track in TimelineTracks)
                        {
                            if (track.TimelineClips.Remove(selected))
                            {
                                selected = null;
                                UpdateInspector();
                                UpdateTimelineClipDisplay();
                                break;
                            }
                        }
                    }
                    break;

                case WinKeys.P:
                    ProgressOverlay_G.IsVisible = true;
                    try
                    {
                        await FFmpegTimelineRenderer.CreateVideoAsync(TimelineTracks, FFmpegExportProgress);
                    }
                    catch (Exception ex)
                    {
                        await DisplayAlertAsync("Export Error", ex.Message, "OK");
                    }
                    ProgressOverlay_G.IsVisible = false;
                    MediaPreview_ME.Source = Path.Combine(FileHelper.GetProxyDirectory(), "preview.mp4");
                    break;
            }
        }

        private void HookKeyDown(object? sender, System.Windows.Forms.KeyEventArgs e)
        {
            if (!HeldKeys.Contains(e.KeyCode))
            {
                HeldKeys.Add(e.KeyCode);
                OnKeyPress(e.KeyCode);
            }
        }

        private void HookKeyUp(object? sender, System.Windows.Forms.KeyEventArgs e)
        {
            HeldKeys.Remove(e.KeyCode);
        }

        private void Timeline_AL_HandlerChanged(object? sender, EventArgs e)
        {
            if (Timeline_AL.Handler?.PlatformView is UIElement nativeTimeline)
            {
                nativeTimeline.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(Timeline_MouseEvent), true);
                nativeTimeline.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(Timeline_MouseEvent), true);
            }
        }

        private void Timeline_AL_HandlerChanging(object? sender, HandlerChangingEventArgs e)
        {
            if (e.OldHandler?.PlatformView is UIElement nativeTimeline)
            {
                nativeTimeline.RemoveHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(Timeline_MouseEvent));
                nativeTimeline.RemoveHandler(UIElement.PointerPressedEvent, new PointerEventHandler(Timeline_MouseEvent));
            }
        }

        private void Timeline_MouseEvent(object sender, PointerRoutedEventArgs e)
        {
            float delta = -e.GetCurrentPoint((UIElement)sender).Properties.MouseWheelDelta / 120.0f;
            if (delta != 0)
            {
                if (HeldKeys.Contains(WinKeys.ControlKey))
                {
                    ShiftTimeline(timeRulerTickToTime * delta);
                }
                else
                {
                    ChangeTimelineZoom(delta);
                }
            }

            if (e.GetCurrentPoint((UIElement)sender).Position.Y > 25 &&
                e.GetCurrentPoint((UIElement)sender).Properties.IsLeftButtonPressed &&
                Path.Combine(FileHelper.GetProxyDirectory(), "preview.mp4") is string path &&
                File.Exists(path) &&
                MediaPreview_ME.Source is not null &&
                MediaPreview_ME.Source is FileMediaSource currentSource &&
                currentSource.Path != path)
            {
                MediaPreview_ME.Source = path;
            }

            e.Handled = true;
        }
        #endregion

        #region ImportedMediaHandler
        private void AddImportedMediaItemToView(string fullClipFilePath, string folderPath)
        {
            if (FileHelper.videoExtensions.Contains(Path.GetExtension(fullClipFilePath)))
            {
                ImportedMedia.Add(new()
                {
                    Thumbnail = "video_placeholder.jpg",
                    Duration = FFmpegHelper.GetDuration(fullClipFilePath),
                    FileDisplayText = new DirectoryInfo(folderPath).Name,
                    FolderPath = folderPath
                });
            }
            else if (FileHelper.audioExtensions.Contains(Path.GetExtension(fullClipFilePath)))
            {
                ImportedMedia.Add(new()
                {
                    Thumbnail = "audio_placeholder.jpg",
                    Duration = FFmpegHelper.GetDuration(fullClipFilePath),
                    FileDisplayText = new DirectoryInfo(folderPath).Name,
                    FolderPath = folderPath
                });
            }
        }

        private void UpdateImportedMediaView()
        {
            foreach (string fileFolderPath in Directory.EnumerateDirectories(FileHelper.GetProxyDirectory()))
            {
                string? clipFile = Directory.EnumerateFiles(fileFolderPath, "clip.mp4").FirstOrDefault() ?? Directory.EnumerateFiles(fileFolderPath, "clip.wav").FirstOrDefault();
                if (String.IsNullOrWhiteSpace(clipFile)) { continue; }

                AddImportedMediaItemToView(clipFile, fileFolderPath);
            }
        }

        private void ImportedMediaItem_Tapped(object sender, TappedEventArgs e)
        {
            ImportedMediaItemDisplay item = (ImportedMediaItemDisplay)((View)sender).BindingContext;

            if (ImportedMediaCollection_CV.SelectionMode == SelectionMode.Single)
            {
                try
                {
                    if (File.Exists(Path.Combine(item.FolderPath, $"clip.mp4")))
                    {
                        MediaPreview_ME.Source = Path.Combine(item.FolderPath, $"clip.mp4");
                    }
                    else if (File.Exists(Path.Combine(item.FolderPath, $"clip.wav")))
                    {
                        MediaPreview_ME.Source = Path.Combine(item.FolderPath, $"clip.wav");
                    }
                }
                catch (Exception) { return; }
            }
            else if (ImportedMediaCollection_CV.SelectionMode == SelectionMode.Multiple)
            {
                if (ImportedMediaCollection_CV.SelectedItems.Contains(item))
                {
                    ImportedMediaCollection_CV.SelectedItems.Remove(item);
                }
                else
                {
                    ImportedMediaCollection_CV.SelectedItems.Add(item);
                }
            }
        }
        #endregion

        #region TopRowButtons
        private async void Import_BTN_Clicked(object? sender, EventArgs e)
        {
            FileResult? file = await FileHelper.PickSingleFileAsync();
            if (file == null) { return; }

            string? folderPathVideo = Path.Combine(FileHelper.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Video");
            string? folderPathAudio = Path.Combine(FileHelper.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Audio");

            if (FFmpegHelper.GetRawVideoAudioData(file.FullPath).VideoStreams.Count == 0) { folderPathVideo = null; }
            if (FFmpegHelper.GetRawVideoAudioData(file.FullPath).AudioStreams.Count == 0) { folderPathAudio = null; }
            if (Directory.Exists(folderPathVideo)) { Directory.Delete(folderPathVideo, true); }
            if (Directory.Exists(folderPathAudio)) { Directory.Delete(folderPathAudio, true); }
            if (folderPathVideo is not null) { Directory.CreateDirectory(folderPathVideo); FFmpegHelper.CopyVideoRemoveAudioAsync(file.FullPath, Path.Combine(folderPathVideo, $"original{Path.GetExtension(file.FullPath)}")); }
            if (folderPathAudio is not null) { Directory.CreateDirectory(folderPathAudio); }

            await FFmpegHelper.Create720pSplitVideoAudioAsync(
                file.FullPath,
                folderPathVideo is null ? null : Path.Combine(folderPathVideo, "clip.mp4"),
                folderPathAudio is null ? null : Path.Combine(folderPathAudio, "clip.wav")
                );

            if (folderPathVideo is not null) { AddImportedMediaItemToView(Path.Combine(folderPathVideo, $"clip.mp4"), folderPathVideo); }
            if (folderPathAudio is not null) { AddImportedMediaItemToView(Path.Combine(folderPathAudio, $"clip.wav"), folderPathAudio); }
        }

        private async void ImportMulti_BTN_Clicked(object? sender, EventArgs e)
        {
            List<FileResult>? files = await FileHelper.PickMultipleFilesAsync();
            if (files == null || files.Count == 0) { return; }

            foreach(FileResult file in files)
            {
                string? folderPathVideo = Path.Combine(FileHelper.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Video");
                string? folderPathAudio = Path.Combine(FileHelper.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Audio");

                if (FFmpegHelper.GetRawVideoAudioData(file.FullPath).VideoStreams.Count == 0) { folderPathVideo = null; }
                if (FFmpegHelper.GetRawVideoAudioData(file.FullPath).AudioStreams.Count == 0) { folderPathAudio = null; }
                if (Directory.Exists(folderPathVideo)) { Directory.Delete(folderPathVideo, true); FFmpegHelper.CopyVideoRemoveAudioAsync(file.FullPath, Path.Combine(folderPathVideo, $"original{Path.GetExtension(file.FullPath)}")); }
                if (Directory.Exists(folderPathAudio)) { Directory.Delete(folderPathAudio, true); }
                if (folderPathVideo is not null) { Directory.CreateDirectory(folderPathVideo); FFmpegHelper.CopyVideoRemoveAudioAsync(file.FullPath, Path.Combine(folderPathVideo, $"original{Path.GetExtension(file.FullPath)}")); }
                if (folderPathAudio is not null) { Directory.CreateDirectory(folderPathAudio); }

                await FFmpegHelper.Create720pSplitVideoAudioAsync(
                    file.FullPath,
                    folderPathVideo is null ? null : Path.Combine(folderPathVideo, "clip.mp4"),
                    folderPathAudio is null ? null : Path.Combine(folderPathAudio, "clip.wav")
                    );

                if (folderPathVideo is not null) { AddImportedMediaItemToView(Path.Combine(folderPathVideo, $"clip.mp4"), folderPathVideo); }
                if (folderPathAudio is not null) { AddImportedMediaItemToView(Path.Combine(folderPathAudio, $"clip.wav"), folderPathAudio); }
            }
        }

        private void DeleteMode_BTN_Clicked(object? sender, EventArgs e)
        {
            deleteImportsMode = !deleteImportsMode;

            if (deleteImportsMode)
            {
                ImportedMediaCollection_CV.SelectedItem = null;
                ImportedMediaCollection_CV.SelectedItems = null;
                ImportedMediaCollection_CV.SelectionMode = SelectionMode.Multiple;
            }
            else
            {
                List<ImportedMediaItemDisplay> tempList = [.. ImportedMediaCollection_CV.SelectedItems.Cast<ImportedMediaItemDisplay>()];

                selected = null;

                if (MediaPreview_ME.Source is not null)
                {
                    string? temp = MediaPreview_ME.Source.ToString()[6..];
                    if (temp is not null && tempList.Any(i => temp == Path.Combine(i.FolderPath, $"clip.mp4") || temp == Path.Combine(i.FolderPath, $"clip.wav")))
                    {
                        MediaPreview_ME.Stop();
                        MediaPreview_ME.Source = null;
                    }
                }

                foreach (ImportedMediaItemDisplay item in tempList)
                {
                    try
                    {
                        Directory.Delete(item.FolderPath, true);
                        ImportedMedia.Remove(item);

                        foreach (TimelineTrack track in TimelineTracks)
                        {
                            track.TimelineClips.RemoveAll(c => c.MediaSource.FolderPath == item.FolderPath);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Imported media deletion failed: {ex.Message}");
                    }
                }

                UpdateTimelineClipDisplay();

                ImportedMediaCollection_CV.SelectedItem = null;
                ImportedMediaCollection_CV.SelectedItems = null;
                ImportedMediaCollection_CV.SelectionMode = SelectionMode.Single;
            }
        }

        private async void Export_BTN_Clicked(object? sender, EventArgs e)
        {
            bool validTimeline = false;
            foreach(TimelineTrack track in TimelineTracks)
            {
                if (track.TimelineClips.Count > 0) 
                { 
                    validTimeline = true; break; 
                }
            }
            if (!validTimeline)
            {
                return;
            }

            string? filePath = await FileHelper.PickMp4SavePathAsync();

            Progress_PB.Progress = 0;
            ProgressOverlay_G.IsVisible = true;

            try
            {
                await FFmpegTimelineRenderer.CreateVideoAsync(
                    TimelineTracks,
                    FFmpegExportProgress,
                    1920, 1080, 60, true, filePath
                );
                await DisplayAlertAsync("Notice", "Operation completed. Exported to:" + filePath, "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Export Error", ex.Message, "OK");
            }
            finally
            {
                ProgressOverlay_G.IsVisible = false;
            }
        }

        private void ResetTimeline_BTN_Clicked(object? sender, EventArgs e)
        {
            TimelineTracks = [new(true), new(true), new(true), new(false), new(false), new(false)];
            selected = null;
            UpdateInspector();
            UpdateTimelineClipDisplay();
        }
        #endregion

        #region MediaPreviewButtonsAndSupport
        private void ToStart_BTN_Pressed(object? sender, EventArgs e)
        {
            MediaPreview_ME.Stop();
        }

        private async void Back10_BTN_Pressed(object? sender, EventArgs e)
        {
            TimeSpan newPos = MediaPreview_ME.Position.Subtract(TimeSpan.FromSeconds(10));
            await MediaPreview_ME.SeekTo((newPos < TimeSpan.Zero) ? TimeSpan.Zero : newPos);
        }

        private void PlayPause_BTN_Pressed(object? sender, EventArgs e)
        {
            if (PlayPause_BTN.Text == "Play")
            {
                MediaPreview_ME.Play();
            }
            else
            {
                MediaPreview_ME.Pause();
            }
        }

        private async void Forward10_BTN_Pressed(object? sender, EventArgs e)
        {
            TimeSpan newPos = MediaPreview_ME.Position.Add(TimeSpan.FromSeconds(10));
            await MediaPreview_ME.SeekTo((newPos > MediaPreview_ME.Duration) ? MediaPreview_ME.Duration : newPos);
        }

        private async void ToEnd_BTN_Pressed(object? sender, EventArgs e)
        {
            MediaPreview_ME.Pause();
            await MediaPreview_ME.SeekTo(MediaPreview_ME.Duration);
        }

        private void SpeedChange_BTN_Pressed(object? sender, EventArgs e)
        {
            if (SpeedChange_BTN.Text == "2x")
            {
                MediaPreview_ME.Speed = 2;
                SpeedChange_BTN.Text = "1x";
            }
            else if (SpeedChange_BTN.Text == "1x")
            {
                MediaPreview_ME.Speed = 1;
                SpeedChange_BTN.Text = "2x";
            }
        }

        private void MediaPreview_ME_StateChanged(object? sender, EventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                PlayPause_BTN.Text = MediaPreview_ME.CurrentState switch
                {
                    MediaElementState.Playing => "Pause",
                    MediaElementState.Paused or
                    MediaElementState.Stopped or
                    MediaElementState.Failed => "Play",
                    _ => PlayPause_BTN.Text
                };
            });
        }

        private void MediaPreview_ME_PositionChanged(object? sender, MediaPositionChangedEventArgs e)
        {
            double newPlayheadX = GeneralHelper.MapFromTimeSpan(e.Position, trackStart, trackEnd, trackBounds.Item1, trackBounds.Item2, false);

            if (newPlayheadX >= trackBounds.Item1 && newPlayheadX <= trackBounds.Item2)
            {
                Playhead.IsVisible = true;
                Playhead.TranslationX = newPlayheadX;
            }
            else
            {
                Playhead.IsVisible = false;
            }
        }
        #endregion

        #region Inspector
        private void UpdateInspector()
        {
            Inspector_VL.BindingContext = selected;

            if (selected == null)
            {
                Volume_VL_Inspector.IsVisible = false;
                Crop_VL_Inspector.IsVisible = false;
                Mute_VL_Inspector.IsVisible = false;
                Trim_VL_Inspector.IsVisible = false;
                return;
            }

            bool isVideo = selected is VideoClip;
            bool isAudio = selected is AudioClip;

            Crop_VL_Inspector.IsVisible = isVideo;
            Volume_VL_Inspector.IsVisible = isAudio;
            Mute_VL_Inspector.IsVisible = isAudio;
            Trim_VL_Inspector.IsVisible = isVideo || isAudio;
            UpdateTrimInspectorValues();

            if (isVideo)
            {
                Rect src = ((VideoClip)selected).SrcCrop;
                Rect des = ((VideoClip)selected).DesCrop;

                Crop_SourceX_S.Value = src.X;
                Crop_SourceW_S.Value = src.Width;
                Crop_SourceY_S.Value = src.Y;
                Crop_SourceH_S.Value = src.Height;

                Crop_DestinationX_S.Value = des.X;
                Crop_DestinationW_S.Value = des.Width;
                Crop_DestinationY_S.Value = des.Y;
                Crop_DestinationH_S.Value = des.Height;
            }
        }

        private void TrimStart_ENT_Unfocused(object sender, FocusEventArgs e)
        {
            if (selected is null || MAUIElementHelper.TimeType_ENT_Unfocused(TrimStart_ENT, selected.TrimStart) is not TimeSpan newValue) { return; }

            if (!selected.TrySetTrimStart(newValue))
            {
                UpdateTrimInspectorValues();
                return;
            }

            UpdateTrimInspectorValues();
            UpdateTimelineClipDisplay();
        }

        private void TrimEnd_ENT_Unfocused(object sender, FocusEventArgs e)
        {
            if (selected is null || MAUIElementHelper.TimeType_ENT_Unfocused(TrimEnd_ENT, selected.TrimEnd) is not TimeSpan newValue) { return; }

            if (!selected.TrySetTrimEnd(newValue))
            {
                UpdateTrimInspectorValues();
                return;
            }

            UpdateTrimInspectorValues();
            UpdateTimelineClipDisplay();
        }

        private void TimelineStart_ENT_Unfocused(object sender, FocusEventArgs e)
        {
            if (selected is null || MAUIElementHelper.TimeType_ENT_Unfocused(TrimTimelineStart_ENT, selected.StartPosition) is not TimeSpan newValue) { return; }

            if (!selected.TrySetStartPosition(newValue))
            {
                UpdateTrimInspectorValues();
                return;
            }

            UpdateTrimInspectorValues();
            UpdateTimelineClipDisplay();
        }

        private void TimelineEnd_ENT_Unfocused(object sender, FocusEventArgs e)
        {
            if (selected is null || MAUIElementHelper.TimeType_ENT_Unfocused(TrimTimelineEnd_ENT, selected.EndPosition) is not TimeSpan newValue) { return; }

            if (!selected.TrySetEndPosition(newValue))
            {
                UpdateTrimInspectorValues();
                return;
            }

            UpdateTrimInspectorValues();
            UpdateTimelineClipDisplay();
        }

        private void UpdateTrimInspectorValues()
        {
            TrimStart_ENT.Text = selected!.TrimStart.ToString(@"hh\:mm\:ss\.fff");
            TrimEnd_ENT.Text = selected!.TrimEnd.ToString(@"hh\:mm\:ss\.fff");
            TrimTimelineStart_ENT.Text = selected!.StartPosition.ToString(@"hh\:mm\:ss\.fff");
            TrimTimelineEnd_ENT.Text = selected!.EndPosition.ToString(@"hh\:mm\:ss\.fff");
        }

        private void ENT_Completed(object sender, EventArgs e)
        {
            if (sender is Entry entry)
            {
                entry.Unfocus();
            }
        }

        private void OnSilderValueChanged(Slider leader, Slider follower)
        {
            if (updatingCropSlider || selected is null || selected is not VideoClip clip) { return; }

            updatingCropSlider = true;

            if (leader.Value + follower.Value > 1.0) { follower.Value = 1.0 - leader.Value; }

            Rect src = clip.SrcCrop;
            Rect des = clip.DesCrop;

            if (leader == Crop_SourceX_S)
            {
                src.X = leader.Value;
                src.Width = follower.Value;

                AbsoluteLayout.SetLayoutBounds(SrcCropPreview_B, new Rect(
                    src.X * SrcCropPreviewContainer_B.Width,
                    src.Y * SrcCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - src.Width - src.X) * SrcCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - src.Height - src.Y) * SrcCropPreviewContainer_B.Height)
                    ));
            }
            else if (leader == Crop_SourceW_S)
            {
                src.X = follower.Value;
                src.Width = leader.Value;

                AbsoluteLayout.SetLayoutBounds(SrcCropPreview_B, new Rect(
                    src.X * SrcCropPreviewContainer_B.Width,
                    src.Y * SrcCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - src.Width - src.X) * SrcCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - src.Height - src.Y) * SrcCropPreviewContainer_B.Height)
                    ));
            }
            else if (leader == Crop_SourceY_S)
            {
                src.Y = leader.Value;
                src.Height = follower.Value;

                AbsoluteLayout.SetLayoutBounds(SrcCropPreview_B, new Rect(
                    src.X * SrcCropPreviewContainer_B.Width,
                    src.Y * SrcCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - src.Width - src.X) * SrcCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - src.Height - src.Y) * SrcCropPreviewContainer_B.Height)
                    ));
            }
            else if (leader == Crop_SourceH_S)
            {
                src.Y = follower.Value;
                src.Height = leader.Value;

                AbsoluteLayout.SetLayoutBounds(SrcCropPreview_B, new Rect(
                    src.X * SrcCropPreviewContainer_B.Width,
                    src.Y * SrcCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - src.Width - src.X) * SrcCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - src.Height - src.Y) * SrcCropPreviewContainer_B.Height)
                    ));
            }

            else if (leader == Crop_DestinationX_S)
            {
                des.X = leader.Value;
                des.Width = follower.Value;

                AbsoluteLayout.SetLayoutBounds(DesCropPreview_B, new Rect(
                    des.X * DesCropPreviewContainer_B.Width,
                    des.Y * DesCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - des.Width - des.X) * DesCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - des.Height - des.Y) * DesCropPreviewContainer_B.Height)
                    ));
            }
            else if (leader == Crop_DestinationW_S)
            {
                des.X = follower.Value;
                des.Width = leader.Value;

                AbsoluteLayout.SetLayoutBounds(DesCropPreview_B, new Rect(
                    des.X * DesCropPreviewContainer_B.Width,
                    des.Y * DesCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - des.Width - des.X) * DesCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - des.Height - des.Y) * DesCropPreviewContainer_B.Height)
                    ));
            }
            else if (leader == Crop_DestinationY_S)
            {
                des.Y = leader.Value;
                des.Height = follower.Value;

                AbsoluteLayout.SetLayoutBounds(DesCropPreview_B, new Rect(
                    des.X * DesCropPreviewContainer_B.Width,
                    des.Y * DesCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - des.Width - des.X) * DesCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - des.Height - des.Y) * DesCropPreviewContainer_B.Height)
                    ));
            }
            else if (leader == Crop_DestinationH_S)
            {
                des.Y = follower.Value;
                des.Height = leader.Value;

                AbsoluteLayout.SetLayoutBounds(DesCropPreview_B, new Rect(
                    des.X * DesCropPreviewContainer_B.Width,
                    des.Y * DesCropPreviewContainer_B.Height,
                    Math.Max(0, (1.0 - des.Width - des.X) * DesCropPreviewContainer_B.Width),
                    Math.Max(0, (1.0 - des.Height - des.Y) * DesCropPreviewContainer_B.Height)
                    ));
            }

            clip.SrcCrop = src;
            clip.DesCrop = des;

            updatingCropSlider = false;
        }
        #endregion

        #region Timeline
        private void Track0_BV_SizeChanged(object? sender, EventArgs e)
        {
            Rect temp = MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV);
            trackBounds = (temp.X, temp.Width);

            UpdateTimeRulerDisplay();
            UpdateTimelineClipDisplay();

            TimelineStart_LB.Text = trackStart.ToString(@"hh\:mm\:ss\.fff");
            TimelineEnd_LB.Text = trackEnd.ToString(@"hh\:mm\:ss\.fff");
            TimelineScale_LB.Text = $"Tick: {timeRulerTickToTime:mm\\:ss\\.fff}";
        }

        public void UpdateTimeRulerDisplay()
        {
            if (Timeline_AL.Width <= 0 && timeRulerTickToTime != TimeSpan.Zero) { return; }

            TimeSpan current = timeRulerTickToTime * (trackStart.Ticks / timeRulerTickToTime.Ticks);
            int i = 0;

            while (current < trackEnd && i < ticks.Length)
            {
                ticks[i].IsVisible = true;
                ticks[i].ScaleY = current.Ticks % (timeRulerTickToTime.Ticks * 60) == 0 ? 8 : current.Ticks % (timeRulerTickToTime.Ticks * 10) == 0 ? 3 : 1;
                ticks[i++].TranslationX = GeneralHelper.MapFromTimeSpan(current, trackStart, trackEnd, trackBounds.Item1, trackBounds.Item2);
                current = current.Add(timeRulerTickToTime);
            }
            for (_ = 0; i < ticks.Length; i++)
            {
                ticks[i].IsVisible = false;
            }

            Playhead.TranslationX = GeneralHelper.MapFromTimeSpan(playheadTimePosition, trackStart, trackEnd, trackBounds.Item1, trackBounds.Item2);
        }

        public void UpdateTimelineClipDisplay()
        {
            double trackHeight = 0.15;
            int clipsDisplayed = 0;
            foreach (TimelineTrack track in TimelineTracks)
            {
                foreach (TimelineClip clip in track.TimelineClips)
                {
                    var currentClip = clips[clipsDisplayed++];
                    currentClip.IsVisible = true;
                    currentClip.BindingContext = clip;

                    double startX = GeneralHelper.MapFromTimeSpan(clip.StartPosition, trackStart, trackEnd, trackBounds.Item1, trackBounds.Item2);
                    double endX = GeneralHelper.MapFromTimeSpan(clip.EndPosition, trackStart, trackEnd, trackBounds.Item1, trackBounds.Item2);

                    currentClip.Stroke = clip == selected ? Colors.Blue : Colors.White;
                    currentClip.BackgroundColor = 
                        (clip is AudioClip audioClip && (
                            audioClip.IsMuted ||
                            audioClip.Volume == 0.0f))
                        ||
                        (clip is VideoClip videoClip && (
                            1 - videoClip.SrcCrop.X - videoClip.SrcCrop.Width == 0.0f ||
                            1 - videoClip.SrcCrop.Y - videoClip.SrcCrop.Height == 0.0f ||
                            1 - videoClip.DesCrop.X - videoClip.DesCrop.Width == 0.0f ||
                            1 - videoClip.DesCrop.Y - videoClip.DesCrop.Height == 0.0f
                        )) ? clipDeactivateColor : clipNormalColor;

                    AbsoluteLayout.SetLayoutBounds(currentClip, new Rect(startX, trackHeight, endX - startX, 0.12));
                }
                trackHeight += 0.15;
            }

            for (int i = clipsDisplayed; i < clips.Length; i++)
            {
                clips[i].IsVisible = false;
            }
        }

        public void ChangeTimelineZoom(float delta)
        {
            TimeSpan oldRange = trackEnd - trackStart;
            if (trackStart != TimeSpan.Zero) { trackStart -= oldRange * delta * 0.1f; }
            trackEnd += oldRange * delta * 0.1f;
            TimeSpan newRange = trackEnd - trackStart;

            if (trackStart < TimeSpan.Zero) { trackStart = TimeSpan.Zero; }
            if (newRange > TimeSpan.FromHours(10)) { trackStart = TimeSpan.Zero; trackEnd = TimeSpan.FromHours(10); newRange = trackEnd - trackStart; }
            else if (newRange < TimeSpan.FromSeconds(1)) { trackEnd = trackStart.Add(TimeSpan.FromSeconds(1)); newRange = trackEnd - trackStart; }

            if (newRange < TimeSpan.FromSeconds(2)) { timeRulerTickToTime = TimeSpan.FromMilliseconds(50); }
            else if (newRange < TimeSpan.FromSeconds(60)) { timeRulerTickToTime = TimeSpan.FromSeconds(1); }
            else if (newRange < TimeSpan.FromMinutes(30)) { timeRulerTickToTime = TimeSpan.FromSeconds(10); }
            else if (newRange < TimeSpan.FromHours(1)) { timeRulerTickToTime = TimeSpan.FromSeconds(60); }
            else { timeRulerTickToTime = TimeSpan.FromMinutes(10); }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                UpdateTimeRulerDisplay();
                UpdateTimelineClipDisplay();

                TimelineStart_LB.Text = trackStart.ToString(@"hh\:mm\:ss\.fff");
                TimelineEnd_LB.Text = trackEnd.ToString(@"hh\:mm\:ss\.fff");
                TimelineScale_LB.Text = $"Tick: {timeRulerTickToTime:mm\\:ss\\.fff}";
            });
        }

        public void ShiftTimeline(TimeSpan delta)
        {
            TimeSpan oldRange = trackEnd - trackStart;
            trackStart += delta;
            if (trackStart < TimeSpan.Zero) { trackStart = TimeSpan.Zero; }
            trackEnd = trackStart + oldRange;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                UpdateTimeRulerDisplay();
                UpdateTimelineClipDisplay();

                TimelineStart_LB.Text = trackStart.ToString(@"hh\:mm\:ss\.fff");
                TimelineEnd_LB.Text = trackEnd.ToString(@"hh\:mm\:ss\.fff");
                TimelineScale_LB.Text = $"Tick: {timeRulerTickToTime:mm\\:ss\\.fff}";
            });
        }

        private void ImportedMediaItem_DragStarting(object sender, Microsoft.Maui.Controls.DragStartingEventArgs e)
        {
            if (sender is View view && view.GestureRecognizers.FirstOrDefault(r => r is DragGestureRecognizer) is not null)
            {
                e.Data.Properties.Add("DraggedItemImportedMedia", view.BindingContext);
            }
        }

        private void TimelineClip_DragStarting(object sender, Microsoft.Maui.Controls.DragStartingEventArgs e)
        {
            if (sender is View view && view.GestureRecognizers.FirstOrDefault(r => r is DragGestureRecognizer) is not null)
            {
                e.Data.Properties.Add("DraggedItemTimelineClip", view.BindingContext);
            }
        }

        private void OnPageDrop(object? sender, DropEventArgs e)
        {
            Point? cursorPosition = e.GetPosition(this);

            if (cursorPosition.HasValue && e.Data.Properties.TryGetValue("DraggedItemImportedMedia", out var ImportedMediaItem))
            {
                HandleImportedMediaDropped(ImportedMediaItem, cursorPosition.Value);
            }

            if (cursorPosition.HasValue && e.Data.Properties.TryGetValue("DraggedItemTimelineClip", out var TimelineClipItem))
            {
                HandleClipDropped(TimelineClipItem, cursorPosition.Value);
            }
        }

        private void HandleImportedMediaDropped(object item, Point cursorPos)
        {
            if (MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.mp4")))
                {
                    TimeSpan fullDuration = FFmpegHelper.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.mp4"));
                    VideoClip clip = new(
                        new("clip", mediaItem.FolderPath, "mp4", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        );
                    TimelineTracks[0].TimelineClips.Add(clip);

                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track1_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.mp4")))
                {
                    TimeSpan fullDuration = FFmpegHelper.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.mp4"));
                    VideoClip clip = new(
                        new("clip", mediaItem.FolderPath, "mp4", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        );
                    TimelineTracks[1].TimelineClips.Add(clip);

                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track2_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.mp4")))
                {
                    TimeSpan fullDuration = FFmpegHelper.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.mp4"));
                    VideoClip clip = new(
                        new("clip", mediaItem.FolderPath, "mp4", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        );
                    TimelineTracks[2].TimelineClips.Add(clip);

                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track3_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.wav")))
                {
                    TimeSpan fullDuration = FFmpegHelper.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.wav"));
                    AudioClip clip = new(
                        new("clip", mediaItem.FolderPath, "wav", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        );
                    TimelineTracks[3].TimelineClips.Add(clip);

                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track4_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.wav")))
                {
                    TimeSpan fullDuration = FFmpegHelper.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.wav"));
                    AudioClip clip = new(
                        new("clip", mediaItem.FolderPath, "wav", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        );
                    TimelineTracks[4].TimelineClips.Add(clip);

                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track5_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.wav")))
                {
                    TimeSpan fullDuration = FFmpegHelper.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.wav"));
                    AudioClip clip = new(
                        new("clip", mediaItem.FolderPath, "wav", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        );
                    TimelineTracks[5].TimelineClips.Add(clip);

                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
        }

        private void HandleClipDropped(object item, Point cursorPos)
        {
            if (item is not TimelineClip clip) { return; }

            if (clip is VideoClip videoClip)
            {
                if (MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(videoClip);
                    }

                    clip.TrySetStartPosition(GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd));

                    TimelineTracks[0].TimelineClips.Add(clip);
                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track1_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(videoClip);
                    }

                    clip.TrySetStartPosition(GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd));

                    TimelineTracks[1].TimelineClips.Add(clip);
                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track2_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(videoClip);
                    }

                    clip.TrySetStartPosition(GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd));

                    TimelineTracks[2].TimelineClips.Add(clip);
                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
            else if (clip is AudioClip audioClip)
            {
                if (MAUIElementHelper.GetBoundsRelativeToPage(Track3_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(audioClip);
                    }

                    clip.TrySetStartPosition(GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd));

                    TimelineTracks[3].TimelineClips.Add(clip);
                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track4_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(audioClip);
                    }

                    clip.TrySetStartPosition(GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd));

                    TimelineTracks[4].TimelineClips.Add(clip);
                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track5_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(audioClip);
                    }

                    clip.TrySetStartPosition(GeneralHelper.MapToTimeSpan(cursorPos.X, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd));

                    TimelineTracks[5].TimelineClips.Add(clip);
                    selected = clip;
                    UpdateInspector();
                    UpdateTimelineClipDisplay();
                }
            }
        }

        private void TimelineClip_Tapped(object sender, TappedEventArgs e)
        {
            if (sender is View view && view.BindingContext is TimelineClip clip)
            {
                selected = clip;
                UpdateInspector();
                UpdateTimelineClipDisplay();
            }
        }
        #endregion

        #region Playhead
        private void OnPlayheadPanUpdated(object sender, PanUpdatedEventArgs e)
        {
            double maxTranslationX = Timeline_AL.Width;
            if (maxTranslationX < 0) return;

            switch (e.StatusType)
            {
                case GestureStatus.Started:
                    draggingPlayhead = true;
                    playheadStartX = Playhead.TranslationX;
                    break;

                case GestureStatus.Running:
                    double targetX = playheadStartX + e.TotalX;

                    Playhead.TranslationX = Math.Clamp(targetX, 0, maxTranslationX);

                    playheadTimePosition = GeneralHelper.MapToTimeSpan(Playhead.TranslationX, trackBounds.Item1, trackBounds.Item2, trackStart, trackEnd);
                    UpdateMediaPosition(playheadTimePosition);
                    break;

                case GestureStatus.Completed:
                case GestureStatus.Canceled:
                    draggingPlayhead = false;
                    break;
            }    
        }

        private void UpdateMediaPosition(TimeSpan progress)
        {
            if (MediaPreview_ME.Duration > TimeSpan.Zero && progress < MediaPreview_ME.Duration)
            {
                MediaPreview_ME.SeekTo(progress);
            }
        }
 
        public void SyncPlayheadtoTime(TimeSpan currentPosition, TimeSpan totalDuration)
        {
            if (draggingPlayhead || totalDuration <= TimeSpan.Zero) return;

            double maxTranslationX = Timeline_AL.Width - Playhead.Width;
            if (maxTranslationX <= 0) return;

            double progress = Math.Clamp(currentPosition.TotalMilliseconds / totalDuration.TotalMilliseconds, 0, 1);
            Playhead.TranslationX = progress * maxTranslationX; 
        }
        #endregion
    }
}