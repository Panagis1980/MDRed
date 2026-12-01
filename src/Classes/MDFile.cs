namespace MDRed.Classes
{
    /// <summary>A file on a cartridge: its name, its size and the blocks it occupies, in file order.</summary>
    public class MDFile
    {
        /// <summary>File name as stored: 10 characters, blank padded.</summary>
        public string FileName { get; set; } = "";

        /// <summary>Size in bytes.</summary>
        public int FileSize { get; set; }

        /// <summary>Indices into <see cref="MDCartridge.Sectors"/>, in file order. -1 marks a missing block.</summary>
        public int[] SectorList { get; set; } = Array.Empty<int>();

        /// <summary>False when a block of the file cannot be found on the cartridge.</summary>
        public bool Complete { get; set; } = true;

        public string DisplayName => FileName.TrimEnd();

        public int Blocks => SectorList.Length;

        public MDFile()
        {
        }

        public MDFile(string fileName)
        {
            FileName = fileName;
        }
    }
}
