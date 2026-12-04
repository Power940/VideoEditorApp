// Third Party
using FFMpegCore;
using Gma.System.MouseKeyHook;

// Local Namesapces
using VideoEditorApp.Data;
using VideoEditorApp.Helper;

// MAUI / built-in C#
using CommunityToolkit.Maui.Core;
using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using WinKeys = System.Windows.Forms.Keys;


namespace VideoEditorApp
{
    public partial class MainPage : ContentPage
    {
        private readonly IKeyboardMouseEvents localHook = Hook.AppEvents();

        private readonly ObservableCollection<ImportedMediaItemDisplay> ImportedMedia = [];
        private readonly TimelineTrack[] TimelineTracks = [new(true), new(true), new(true), new(false), new(false), new(false)];
        private readonly HashSet<WinKeys> HeldKeys = [];
        private readonly BoxView[] ticks = new BoxView[800];
        private readonly Border[] clips = new Border[150];
        private TimelineClip? selected;

        private TimeSpan trackStart = TimeSpan.Zero;
        private TimeSpan trackEnd = TimeSpan.FromMinutes(2);

        private bool deleteImportsMode = false;
        private float TimelineScalePixelPerSecond = 10.0f;


        public MainPage()
        {
            InitializeComponent();

            ImportedMediaCollection_CV.ItemsSource = ImportedMedia;

            TapGestureRecognizer tapGesture = new();
            DragGestureRecognizer dragGesture = new();

            tapGesture.Tapped += TimelineClip_Tapped;
            dragGesture.DragStarting += TimelineClip_DragStarting;

            for (int i = 0; i < ticks.Length; i++)
            {
                ticks[i] = new BoxView
                {
                    IsVisible = false,
                    BackgroundColor = Color.FromArgb("#FF666666")
                };
                AbsoluteLayout.SetLayoutBounds(ticks[i], new RectF(0, 0, 2, (i % 60 == 0) ? 20 : (i % 10 == 0) ? 10 : 5));
                Timeline_AL.Add(ticks[i]);
            }
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = new Border
                {
                    IsVisible = false,
                    Stroke = Colors.White,
                    StrokeThickness = 1,
                    BackgroundColor = Color.FromArgb("#FF777777"),
                    Content = new Image
                    {
                        Aspect = Aspect.AspectFill
                    },
                    GestureRecognizers =
                    {
                        tapGesture,
                        dragGesture
                    }
                };
                AbsoluteLayout.SetLayoutFlags(clips[i], Microsoft.Maui.Layouts.AbsoluteLayoutFlags.YProportional | Microsoft.Maui.Layouts.AbsoluteLayoutFlags.HeightProportional);
                Timeline_AL.Add(clips[i]);
            }
            
            SubscribeMouseKeyHook();
            UpdateImportedMediaView();

            Timeline_AL.HandlerChanged += Timeline_AL_HandlerChanged;
            Timeline_AL.HandlerChanging += Timeline_AL_HandlerChanging;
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

        private void OnKeyPress(WinKeys key)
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
                    OnTimelineZoomRequested(-0.5f);
                    break;

                case WinKeys.Oemplus:
                    OnTimelineZoomRequested(0.5f);
                    break;

                case WinKeys.Delete:
                    if (selected is not null)
                    {
                        foreach (TimelineTrack track in TimelineTracks)
                        {
                            if (track.TimelineClips.Remove(selected))
                            {
                                UpdateClipDisplay();
                                selected = null;
                                UpdateInspector();
                                break;
                            }
                        }
                    }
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

        private void HookMouseDownExt(object? sender, MouseEventExtArgs e)
        {
            Console.WriteLine("MouseDown: \t{0}; \t System Timestamp: \t{1}", e.Button, e.Timestamp);

            // uncommenting the following line will suppress the middle mouse button click
            // if (e.Buttons == MouseButtons.Middle) { e.Handled = true; }
        }

        private void HookMouseWheel(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            OnTimelineZoomRequested(e.Delta / 120.0f);
        }

        private void Timeline_AL_HandlerChanged(object? sender, EventArgs e)
        {
            if (Timeline_AL.Handler?.PlatformView is UIElement nativeTimeline)
            {
                nativeTimeline.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(Timeline_MouseScroll), true);
            }
        }

        private void Timeline_AL_HandlerChanging(object? sender, HandlerChangingEventArgs e)
        {
            if (e.OldHandler?.PlatformView is UIElement nativeTimeline)
            {
                nativeTimeline.RemoveHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(Timeline_MouseScroll));
            }
        }

        private void Timeline_MouseScroll(object sender, PointerRoutedEventArgs e)
        {
            int delta = e.GetCurrentPoint((UIElement)sender).Properties.MouseWheelDelta;
            OnTimelineZoomRequested(delta / 120.0f * 0.5f);
            e.Handled = true;
        }

        #endregion

        #region ImportedMediaHandler
        private void AddImportedMediaItemToView(string fullClipFilePath, string folderPath)
        {
            if (FileHelperMethods.videoExtensions.Contains(Path.GetExtension(fullClipFilePath)))
            {
                ImportedMedia.Add(new()
                {
                    Thumbnail = "video_placeholder.jpg",
                    Duration = FileHelperMethods.GetDuration(fullClipFilePath),
                    FileDisplayText = new DirectoryInfo(folderPath).Name,
                    FolderPath = folderPath
                });
            }
            else if (FileHelperMethods.audioExtensions.Contains(Path.GetExtension(fullClipFilePath)))
            {
                ImportedMedia.Add(new()
                {
                    Thumbnail = "audio_placeholder.jpg",
                    Duration = FileHelperMethods.GetDuration(fullClipFilePath),
                    FileDisplayText = new DirectoryInfo(folderPath).Name,
                    FolderPath = folderPath
                });
            }
        }

        private void UpdateImportedMediaView()
        {
            foreach (string fileFolderPath in Directory.EnumerateDirectories(FileHelperMethods.GetProxyDirectory()))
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
            FileResult? file = await FileHelperMethods.PickSingleFileAsync();
            if (file == null) { return; }

            string? folderPathVideo = Path.Combine(FileHelperMethods.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Video");
            string? folderPathAudio = Path.Combine(FileHelperMethods.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Audio");

            if (FileHelperMethods.GetRawVideoAudioData(file.FullPath).VideoStreams.Count == 0) { folderPathVideo = null; }
            if (FileHelperMethods.GetRawVideoAudioData(file.FullPath).AudioStreams.Count == 0) { folderPathAudio = null; }
            if (Directory.Exists(folderPathVideo)) { Directory.Delete(folderPathVideo, true); }
            if (Directory.Exists(folderPathAudio)) { Directory.Delete(folderPathAudio, true); }
            if (folderPathVideo is not null) { Directory.CreateDirectory(folderPathVideo); }
            if (folderPathAudio is not null) { Directory.CreateDirectory(folderPathAudio); }

            await FileHelperMethods.Create720pSplitVideoAudioAsync(
                file.FullPath,
                folderPathVideo is null ? null : Path.Combine(folderPathVideo, "clip.mp4"),
                folderPathAudio is null ? null : Path.Combine(folderPathAudio, "clip.wav")
                );

            if (folderPathVideo is not null) { AddImportedMediaItemToView(Path.Combine(folderPathVideo, $"clip.mp4"), folderPathVideo); }
            if (folderPathAudio is not null) { AddImportedMediaItemToView(Path.Combine(folderPathAudio, $"clip.wav"), folderPathAudio); }
        }

        private async void ImportMulti_BTN_Clicked(object? sender, EventArgs e)
        {
            List<FileResult>? files = await FileHelperMethods.PickMultipleFilesAsync();
            if (files == null || files.Count == 0) { return; }

            foreach(FileResult file in files)
            {
                string? folderPathVideo = Path.Combine(FileHelperMethods.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Video");
                string? folderPathAudio = Path.Combine(FileHelperMethods.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName) + "_Audio");

                if (FileHelperMethods.GetRawVideoAudioData(file.FullPath).VideoStreams.Count == 0) { folderPathVideo = null; }
                if (FileHelperMethods.GetRawVideoAudioData(file.FullPath).AudioStreams.Count == 0) { folderPathAudio = null; }
                if (Directory.Exists(folderPathVideo)) { Directory.Delete(folderPathVideo, true); }
                if (Directory.Exists(folderPathAudio)) { Directory.Delete(folderPathAudio, true); }
                if (folderPathVideo is not null) { Directory.CreateDirectory(folderPathVideo); }
                if (folderPathAudio is not null) { Directory.CreateDirectory(folderPathAudio); }

                await FileHelperMethods.Create720pSplitVideoAudioAsync(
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

                if (MediaPreview_ME.Source is not null)
                {
                    string? temp = MediaPreview_ME.Source.ToString()[6..];
                    if (temp is not null && tempList.Any(i => temp == Path.Combine(i.FolderPath, $"clip.mp4") || temp == Path.Combine(i.FolderPath, $"clip.wav")))
                    {
                        MediaPreview_ME.Source = null;
                        MediaPreview_ME.Stop();
                    }
                }

                foreach (ImportedMediaItemDisplay item in tempList)
                {
                    try
                    {
                        Directory.Delete(item.FolderPath, true);
                        ImportedMedia.Remove(item);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Imported media deletion failed: {ex.Message}");
                    }
                }

                ImportedMediaCollection_CV.SelectedItem = null;
                ImportedMediaCollection_CV.SelectedItems = null;
                ImportedMediaCollection_CV.SelectionMode = SelectionMode.Single;
            }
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
        #endregion

        #region Inspector
        private void UpdateInspector()
        {
            if (selected == null)
            {
                Volume_VL_Inspector.IsVisible = false;
                Crop_VL_Inspector.IsVisible = false;
                return;
            }

            Inspector_VL.BindingContext = selected;

            if (selected is VideoClip)
            {
                Volume_VL_Inspector.IsVisible = false;
                Crop_VL_Inspector.IsVisible = true;
            }
            else
            {
                Volume_VL_Inspector.IsVisible = true;
                Crop_VL_Inspector.IsVisible = false;
                Volume_SL.Value = ((AudioClip)selected).Volume;
            }
        }
        #endregion

        #region Timeline
        public void UpdateTimeScale(object? sender, EventArgs e)
        {
            if (Timeline_AL.Width <= 0 || Timeline_AL.Height <= 0)
            {
                return;
            }

            int needed = (int)Timeline_AL.Width / (int)TimelineScalePixelPerSecond;
            needed = needed > ticks.Length ? ticks.Length : needed;

            for (int i = 0; i < needed; i++)
            {
                ticks[i].IsVisible = true;
                ticks[i].TranslationX = TimelineScalePixelPerSecond * i;
            }
            for (int i = needed; i < ticks.Length; i++)
            {
                ticks[i].IsVisible = false;
            }

            UpdateClipDisplay();
        }

        public void UpdateClipDisplay()
        {
            Rect track0Bounds = MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV);
            (double, double) range = (track0Bounds.X, track0Bounds.Width);

            double trackHeight = 0.15;
            int clipsDisplayed = 0;
            foreach (TimelineTrack track in TimelineTracks)
            {
                foreach (TimelineClip clip in track.TimelineClips)
                {
                    var currentClip = clips[clipsDisplayed++];
                    currentClip.IsVisible = true;
                    currentClip.BindingContext = clip;

                    double startX = GeneralHelper.MapFromTimeSpan(clip.StartPosition, trackStart, trackEnd, range.Item1, range.Item2);
                    double endX = GeneralHelper.MapFromTimeSpan(clip.EndPosition, trackStart, trackEnd, range.Item1, range.Item2);

                    AbsoluteLayout.SetLayoutBounds(currentClip, new Rect(startX, trackHeight, endX - startX, 0.12));
                }
                trackHeight += 0.15;
            }

            for (int i = clipsDisplayed; i < clips.Length; i++)
            {
                clips[i].IsVisible = false;
            }
        }

        public void OnTimelineZoomRequested(float delta)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                TimelineScalePixelPerSecond += delta;

                if (TimelineScalePixelPerSecond < 1)
                {
                    TimelineScalePixelPerSecond = 1;
                }

                UpdateTimeScale(null, EventArgs.Empty);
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
            Rect track0Bounds = MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV);
            (double, double) range = (track0Bounds.X, track0Bounds.Width);

            if (track0Bounds.Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.mp4")))
                {
                    TimeSpan fullDuration = FileHelperMethods.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.mp4"));
                    TimelineTracks[0].TimelineClips.Add(new VideoClip(
                        new("clip", mediaItem.FolderPath, "mp4", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        ));

                    UpdateClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track1_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.mp4")))
                {
                    TimeSpan fullDuration = FileHelperMethods.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.mp4"));
                    TimelineTracks[1].TimelineClips.Add(new VideoClip(
                        new("clip", mediaItem.FolderPath, "mp4", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        ));

                    UpdateClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track2_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.mp4")))
                {
                    TimeSpan fullDuration = FileHelperMethods.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.mp4"));
                    TimelineTracks[2].TimelineClips.Add(new VideoClip(
                        new("clip", mediaItem.FolderPath, "mp4", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        ));

                    UpdateClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track3_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.wav")))
                {
                    TimeSpan fullDuration = FileHelperMethods.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.wav"));
                    TimelineTracks[3].TimelineClips.Add(new AudioClip(
                        new("clip", mediaItem.FolderPath, "wav", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        ));

                    UpdateClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track4_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.wav")))
                {
                    TimeSpan fullDuration = FileHelperMethods.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.wav"));
                    TimelineTracks[4].TimelineClips.Add(new AudioClip(
                        new("clip", mediaItem.FolderPath, "wav", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        ));

                    UpdateClipDisplay();
                }
            }
            else if (MAUIElementHelper.GetBoundsRelativeToPage(Track5_BV).Contains(cursorPos))
            {
                if (item is ImportedMediaItemDisplay mediaItem && File.Exists(Path.Combine(mediaItem.FolderPath, "clip.wav")))
                {
                    TimeSpan fullDuration = FileHelperMethods.GetDuration(Path.Combine(mediaItem.FolderPath, "clip.wav"));
                    TimelineTracks[5].TimelineClips.Add(new AudioClip(
                        new("clip", mediaItem.FolderPath, "wav", fullDuration),
                        GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd),
                        TimeSpan.Zero,
                        fullDuration
                        ));

                    UpdateClipDisplay();
                }
            }
        }

        private void HandleClipDropped(object item, Point cursorPos)
        {
            if (item is not TimelineClip clip)
            {
                return;
            }

            Rect track0Bounds = MAUIElementHelper.GetBoundsRelativeToPage(Track0_BV);
            (double, double) range = (track0Bounds.X, track0Bounds.Width);

            if (clip is VideoClip videoClip)
            {
                if (track0Bounds.Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(videoClip);
                    }

                    clip.StartPosition = GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd);
                    clip.EndPosition = clip.StartPosition + clip.TrimDuration;

                    TimelineTracks[0].TimelineClips.Add(clip);
                    UpdateClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track1_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(videoClip);
                    }

                    clip.StartPosition = GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd);
                    clip.EndPosition = clip.StartPosition + clip.TrimDuration;

                    TimelineTracks[1].TimelineClips.Add(clip);
                    UpdateClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track2_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(videoClip);
                    }

                    clip.StartPosition = GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd);
                    clip.EndPosition = clip.StartPosition + clip.TrimDuration;

                    TimelineTracks[2].TimelineClips.Add(clip);
                    UpdateClipDisplay();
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

                    clip.StartPosition = GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd);
                    clip.EndPosition = clip.StartPosition + clip.TrimDuration;

                    TimelineTracks[3].TimelineClips.Add(clip);
                    UpdateClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track4_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(audioClip);
                    }

                    clip.StartPosition = GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd);
                    clip.EndPosition = clip.StartPosition + clip.TrimDuration;

                    TimelineTracks[4].TimelineClips.Add(clip);
                    UpdateClipDisplay();
                }
                else if (MAUIElementHelper.GetBoundsRelativeToPage(Track5_BV).Contains(cursorPos))
                {
                    foreach (TimelineTrack track in TimelineTracks)
                    {
                        track.TimelineClips.Remove(audioClip);
                    }

                    clip.StartPosition = GeneralHelper.MapToTimeSpan(cursorPos.X, range.Item1, range.Item2, trackStart, trackEnd);
                    clip.EndPosition = clip.StartPosition + clip.TrimDuration;

                    TimelineTracks[5].TimelineClips.Add(clip);
                    UpdateClipDisplay();
                }
            }
        }

        private void TimelineClip_Tapped(object sender, TappedEventArgs e)
        {
            if (sender is View view && view.BindingContext is TimelineClip clip)
            {
                selected = clip;
                UpdateInspector();
            }
        }
        #endregion
    }
}
