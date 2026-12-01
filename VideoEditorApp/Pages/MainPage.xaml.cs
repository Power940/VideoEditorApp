// Third Party
using FFMpegCore;
using Gma.System.MouseKeyHook;

// Local Namesapces
using VideoEditorApp.Data;
using VideoEditorApp.Helper;

// MAUI / built-in C#
using CommunityToolkit.Maui.Core;
using System.Collections.ObjectModel;
using Microsoft.Maui.Controls.Shapes;


namespace VideoEditorApp
{
    public partial class MainPage : ContentPage
    {
        private ObservableCollection<ImportedMediaItemDisplay> ImportedMedia { get; set; } = [];
        private TimelineTrack[] TimelineTracks { get; set; } = [ new(true), new(true), new(true), new(false), new(false), new(false) ];
        private bool deleteImportsMode = false;
        private bool ignoreSelectionChangedImportedMedia = false;
        private readonly IKeyboardMouseEvents localHook = Hook.AppEvents();
        private float TimelineScalePixelPerSecond { get; set; } = 10.0f;
        private readonly BoxView[] ticks = new BoxView[400];
        private readonly Border[] clips = new Border[150];

        public MainPage()
        {
            InitializeComponent();

            ImportedMediaCollection_CV.ItemsSource = ImportedMedia;

            for (int i = 0; i < ticks.Length; i++)
            {
                ticks[i] = new BoxView
                {
                    BackgroundColor = Color.FromArgb("#FF666666"),
                    IsVisible = false
                };
                AbsoluteLayout.SetLayoutBounds(ticks[i], new RectF(0, 0, 2, 5));
                Timeline_AL.Add(ticks[i]);
            }

            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = new Border
                {
                    IsVisible = false,
                    Content = new Image
                    {
                        Aspect = Aspect.AspectFill
                    }
                };
                AbsoluteLayout.SetLayoutFlags(clips[i], Microsoft.Maui.Layouts.AbsoluteLayoutFlags.YProportional);
                AbsoluteLayout.SetLayoutFlags(clips[i], Microsoft.Maui.Layouts.AbsoluteLayoutFlags.HeightProportional);
                Timeline_AL.Add(clips[i]);
            }

            UpdateImportedMediaView();

            SubscribeMouseKeyHook();
        }

        #region MouseKeyHook
        public void SubscribeMouseKeyHook()
        {
            localHook.MouseDownExt += GlobalHookMouseDownExt;
            localHook.KeyPress += GlobalHookKeyPress;
        }

        public void UnsubscribeMouseKeyHook()
        {
            localHook.MouseDownExt -= GlobalHookMouseDownExt;
            localHook.KeyPress -= GlobalHookKeyPress;

            //It is recommened to dispose it
            localHook.Dispose();
        }

        private void GlobalHookKeyPress(object? sender, System.Windows.Forms.KeyPressEventArgs e)
        {
            switch (e.KeyChar)
            {
                case (char)32:
                    PlayPause_BTN_Pressed(null, new());
                    break;

                case 'h':
                    ToStart_BTN_Pressed(null, new());
                    break;

                case 'j':
                    Back10_BTN_Pressed(null, new());
                    break;

                case 'k':
                    Forward10_BTN_Pressed(null, new());
                    break;

                case 'l':
                    ToEnd_BTN_Pressed(null, new());
                    break;

                case 'r':
                    SpeedChange_BTN_Pressed(null, new());
                    break;
            }
        }

        private void GlobalHookMouseDownExt(object? sender, MouseEventExtArgs e)
        {
            Console.WriteLine("MouseDown: \t{0}; \t System Timestamp: \t{1}", e.Button, e.Timestamp);

            // uncommenting the following line will suppress the middle mouse button click
            // if (e.Buttons == MouseButtons.Middle) { e.Handled = true; }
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
                string? clipFile = Directory.EnumerateFiles(fileFolderPath, "clip.*").FirstOrDefault();
                if (String.IsNullOrWhiteSpace(clipFile)) { continue; }

                AddImportedMediaItemToView(clipFile, fileFolderPath);
            }
        }

        private void ImportedMediaCollection_CV_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (ignoreSelectionChangedImportedMedia) { return; }
            ImportedMediaItemDisplay item = (ImportedMediaItemDisplay)ImportedMediaCollection_CV.SelectedItem;
            try
            {
                MediaPreview_ME.Source = Path.Combine(item.FolderPath, $"clip.mp4");
            }
            catch (Exception) { return; }
        }
        #endregion

        #region TopRowButtons
        private async void Import_BTN_Clicked(object? sender, EventArgs e)
        {
            FileResult? file = await FileHelperMethods.PickSingleFileAsync();
            if (file == null) { return; }

            string folderPath = Path.Combine(FileHelperMethods.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName));

            if (Directory.Exists(folderPath))
            {
                folderPath += "(1)";
                int i = 2;
                while (Directory.Exists(folderPath))
                {
                    folderPath = $"{folderPath[..^2]}{i++})";
                }
            }

            Directory.CreateDirectory(folderPath);

            File.Copy(file.FullPath, Path.Combine(folderPath, $"clip{Path.GetExtension(file.FileName)}"));

            AddImportedMediaItemToView(Path.Combine(folderPath, $"clip{Path.GetExtension(file.FileName)}"), folderPath);
        }

        private async void ImportMulti_BTN_Clicked(object? sender, EventArgs e)
        {
            List<FileResult>? files = await FileHelperMethods.PickMultipleFilesAsync();
            if (files == null || files.Count == 0) { return; }

            foreach(FileResult file in files)
            {
                string folderPath = Path.Combine(FileHelperMethods.GetProxyDirectory(), Path.GetFileNameWithoutExtension(file.FileName));

                if (Directory.Exists(folderPath))
                {
                    folderPath += "(1)";
                    int i = 2;
                    while (Directory.Exists(folderPath))
                    {
                        folderPath = $"{folderPath[..^2]}{i++})";
                    }
                }

                Directory.CreateDirectory(folderPath);

                File.Copy(file.FullPath, Path.Combine(folderPath, $"clip{Path.GetExtension(file.FileName)}"));

                AddImportedMediaItemToView(Path.Combine(folderPath, $"clip{Path.GetExtension(file.FileName)}"), folderPath);
            }
        }

        private void DeleteMode_BTN_Clicked(object? sender, EventArgs e)
        {
            deleteImportsMode = !deleteImportsMode;

            if (deleteImportsMode)
            {
                ignoreSelectionChangedImportedMedia = true;
                ImportedMediaCollection_CV.SelectedItem = null;
                ImportedMediaCollection_CV.SelectedItems = null;
                ImportedMediaCollection_CV.SelectionMode = SelectionMode.Multiple;
            }
            else
            {
                List<ImportedMediaItemDisplay> tempList = [.. ImportedMediaCollection_CV.SelectedItems.Cast<ImportedMediaItemDisplay>()];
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
                ignoreSelectionChangedImportedMedia = false;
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
        }

        public void UpdateClipDisplay()
        {
            float trackHeight = 15.0f;
            int clipsDisplayed = 0;
            foreach (var track in TimelineTracks)
            {
                foreach (var clip in track.TimelineClips)
                {
                    var currentClip = clips[clipsDisplayed++];
                    AbsoluteLayout.SetLayoutBounds(currentClip, new RectF(0, 0, 2, 5));
                }
                trackHeight += 15.0f;
            }

            for (int i = clipsDisplayed; i < clips.Count(); i++)
            {
                clips[i].IsVisible = false;
            }
        }
        #endregion
    }
}
