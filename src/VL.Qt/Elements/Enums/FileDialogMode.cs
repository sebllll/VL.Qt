namespace VL.Qt.Elements
{
    /// <summary>What a file dialog asks for. The values are Qt's file modes.</summary>
    public enum FileDialogMode
    {
        /// <summary>One existing file to open.</summary>
        Open = 0,
        /// <summary>One or more existing files to open.</summary>
        OpenMultiple = 1,
        /// <summary>A file to save, which may not exist yet.</summary>
        Save = 2,
    }
}
