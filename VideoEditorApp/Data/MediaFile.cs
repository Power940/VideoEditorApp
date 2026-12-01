namespace VideoEditorApp.Data
{
    public class MediaFile(string fileName, string folderPath, string fileType, TimeSpan fileDuration)
    {
        public string FileName { get; set; } = fileName;
        public string FolderPath { get; set; } = folderPath;
        public string FileType { get; set; } = fileType;
        public TimeSpan FileDuration { get; set; } = fileDuration;

        public override string ToString()
        {
            return $"File Name: {FileName}, File Path: {FolderPath}, File Type: {FileType}, File Duration: {FileDuration}";
        }

    }
}
