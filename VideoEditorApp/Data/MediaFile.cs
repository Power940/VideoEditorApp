namespace VideoEditorApp.Data
{
    public class MediaFile
    {
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public string FileType { get; set; }
        public string FileDuration { get; set; }

        MediaFile(string fileName, string filePath, string fileType, string fileDuration)
        {
            FileName = fileName;
            FilePath = filePath;
            FileType = fileType;
            FileDuration = fileDuration;
        }

        public override string ToString()
        {
            return $"File Name: {FileName}, File Path: {FilePath}, File Type: {FileType}, File Duration: {FileDuration}";
        }

    }
}
