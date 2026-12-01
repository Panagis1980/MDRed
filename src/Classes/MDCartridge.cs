using System.Text;

namespace MDRed.Classes
{
    /// <summary>
    /// A Microdrive cartridge: 254 blocks plus the write-protect byte, and the files stored in them.
    /// There are two kinds, kept apart: a Spectrum cartridge (MDR, names of 10 characters) and a QL
    /// cartridge (MDV, full QL names with their QL headers). <see cref="IsMdv"/> says which.
    /// Blocks are kept in the order of the image. <see cref="FileList"/> is rebuilt after each change.
    /// </summary>
    public class MDCartridge
    {
        public const int BlockCount = 254;
        public const int BlockSize = 543;
        public const int ImageSize = BlockCount * BlockSize + 1;   // + write-protect byte
        private const int DataLen = Sector.DataLen;
        private const int QlHeaderLen = 64;
        public const int MdrNameMax = Sector.NameLen;   // 10
        public const int QlNameMax = 36;

        public List<Sector> Sectors { get; private set; } = new();
        public List<MDFile> FileList { get; private set; } = new();

        /// <summary>Cartridge name, 10 characters, blank padded.</summary>
        public string HDNAME { get; private set; } = "";

        public byte WriteProtection { get; set; }

        /// <summary>True when there are changes that have not been saved.</summary>
        public bool Dirty { get; private set; }

        /// <summary>True for a QL cartridge (MDV): files keep their full QL names and their QL headers.</summary>
        public bool IsMdv { get; private set; }

        public MDCartridge(string name = "Empty", bool mdv = false)
        {
            New(name, mdv);
        }

        /// <summary>Replaces the cartridge with a blank one of the given kind.</summary>
        public void New(string name, bool mdv = false)
        {
            IsMdv = mdv;
            HDNAME = Sector.Fit(name, Sector.NameLen);
            Sectors = new List<Sector>(BlockCount);
            for (int i = 0; i < BlockCount; i++)
            {
                Sectors.Add(new Sector((byte)(BlockCount - i), HDNAME));
            }
            WriteProtection = 0;
            Dirty = false;
            PopulateFileList();
        }

        /// <summary>
        /// Reads an .mdr image. Returns the numbers of the used blocks whose checksums are wrong
        /// (an empty list when everything checks out). The image is not changed on disk.
        /// </summary>
        public List<int> Open(string path)
        {
            byte[] buf = File.ReadAllBytes(path);
            if (buf.Length != ImageSize)
            {
                throw new InvalidDataException(
                    $"'{Path.GetFileName(path)}' is not a Microdrive image: {buf.Length} bytes, expected {ImageSize}.");
            }

            var sectors = new List<Sector>(BlockCount);
            var bad = new List<int>();
            for (int i = 0; i < BlockCount; i++)
            {
                int o = i * BlockSize;
                var s = new Sector
                {
                    HDFLAG = buf[o],
                    HDNUMB = buf[o + 1],
                    Unused = buf[(o + 2)..(o + 4)],
                    HDNAME = Encoding.Latin1.GetString(buf, o + 4, Sector.NameLen),
                    HDCHK = buf[o + 14],
                    RECFLG = buf[o + 15],
                    RECNUM = buf[o + 16],
                    RECLEN = buf[(o + 17)..(o + 19)],
                    RECNAM = Encoding.Latin1.GetString(buf, o + 19, Sector.NameLen),
                    DESCHK = buf[o + 29],
                    DataBlock = buf[(o + 30)..(o + 30 + DataLen)],
                    DCHK = buf[o + 30 + DataLen],
                };
                s.FileKey = s.RECNAM;
                if (!s.IsFree && !s.ChecksumsOk)
                {
                    bad.Add(s.HDNUMB);
                }
                sectors.Add(s);
            }

            Sectors = sectors;
            HDNAME = Sectors[0].HDNAME;
            IsMdv = false;
            WriteProtection = buf[ImageSize - 1];
            PopulateFileList();
            Dirty = false;
            return bad;
        }

        /// <summary>
        /// Reads a QL MDV image into this cartridge. Each file keeps its full QL name and its QL header.
        /// Returns what could not be loaded (duplicate names, files that do not fit) and the notes on the image.
        /// </summary>
        public List<string> OpenMdv(string path)
        {
            var contents = MdvFormat.Read(path);
            var warnings = new List<string>(contents.Warnings);
            var fresh = new MDCartridge(contents.Medium.Length == 0 ? "Empty" : contents.Medium, mdv: true);
            foreach (var (name, raw) in contents.Files)
            {
                try
                {
                    fresh.AddRawFile(name, raw);
                }
                catch (Exception ex)
                {
                    warnings.Add($"'{name}' not loaded: {ex.Message}");
                }
            }

            Sectors = fresh.Sectors;
            HDNAME = fresh.HDNAME;
            IsMdv = true;
            WriteProtection = 0;
            PopulateFileList();
            Dirty = false;
            return warnings;
        }

        /// <summary>
        /// Writes the cartridge as an .mdr image. Only for a Spectrum cartridge.
        /// Checksums are recalculated only for blocks changed in this session, so blocks that were
        /// already bad stay visible as bad.
        /// </summary>
        public void Save(string path)
        {
            if (IsMdv)
            {
                throw new InvalidOperationException("A QL cartridge is saved as MDV, not MDR.");
            }

            var buf = new byte[ImageSize];
            for (int i = 0; i < BlockCount; i++)
            {
                var s = Sectors[i];
                if (s.Modified)
                {
                    s.UpdateChecksums();
                    s.Modified = false;
                }

                int o = i * BlockSize;
                buf[o] = s.HDFLAG;
                buf[o + 1] = s.HDNUMB;
                s.Unused.CopyTo(buf, o + 2);
                Sector.NameBytes(s.HDNAME).CopyTo(buf, o + 4);
                buf[o + 14] = s.HDCHK;
                buf[o + 15] = s.RECFLG;
                buf[o + 16] = s.RECNUM;
                s.RECLEN.CopyTo(buf, o + 17);
                Sector.NameBytes(s.RECNAM).CopyTo(buf, o + 19);
                buf[o + 29] = s.DESCHK;
                s.DataBlock.CopyTo(buf, o + 30);
                buf[o + 30 + DataLen] = s.DCHK;
            }
            buf[ImageSize - 1] = WriteProtection;

            // write beside the target first, so a failed save never leaves a half-written image
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, buf);
            File.Move(temp, path, true);
            Dirty = false;
        }

        /// <summary>Called after the cartridge has been saved (MDV), so it has no unsaved changes.</summary>
        public void MarkSaved() => Dirty = false;

        /// <summary>Number of free blocks.</summary>
        public int FreeBlockCount => Sectors.Count(s => s.IsFree);

        /// <summary>Index of the file with this name, or -1.</summary>
        public int FindFile(string name)
        {
            string key = KeyOf(name);
            return FileList.FindIndex(f => f.FileName == key);
        }

        /// <summary>Index in <see cref="Sectors"/> of the block with this sector number (1-254), or -1.</summary>
        public int SectorIndexOfBlock(int blockNumber) => Sectors.FindIndex(s => s.HDNUMB == blockNumber);

        /// <summary>Index in <see cref="FileList"/> of the file that uses this block, or -1 for none.</summary>
        public int FileIndexOfSector(int sectorIndex) =>
            FileList.FindIndex(f => f.SectorList.Contains(sectorIndex));

        /// <summary>The name shown for a file.</summary>
        public string DisplayNameOf(int index) => FileList[index].DisplayName;

        /// <summary>The name a file has in an MDV: its QL name (for a QL cartridge), otherwise its name with '.' as '_'.</summary>
        public string QlNameOf(int index) => IsMdv ? FileList[index].FileName : MdvFormat.QlName(FileList[index].DisplayName);

        /// <summary>
        /// Adds a file from disk. On a Spectrum cartridge the name is the file name (10 characters at most);
        /// on a QL cartridge it is the file name with '.' as '_', as the QL tools name files.
        /// </summary>
        public void AddFile(string path)
        {
            string name = Path.GetFileName(path);
            AddFileBytes(IsMdv ? MdvFormat.QlName(name) : name, File.ReadAllBytes(path));
        }

        /// <summary>
        /// Adds a file with the given name and contents, using free blocks. On a QL cartridge the file
        /// gets a QL header (name, length); the contents are the data after it.
        /// </summary>
        public void AddFileBytes(string name, byte[] data)
        {
            if (IsMdv)
            {
                CheckQlName(name);
                AddRawFile(name.Trim(), MdvFormat.QlFile(name.Trim(), data));
                return;
            }

            name = CheckName(name);
            if (data.Length == 0)
            {
                throw new InvalidOperationException("An empty file cannot be stored on a Spectrum Microdrive.");
            }
            if (FindFile(name) >= 0)
            {
                throw new InvalidOperationException($"There is already a file called '{name}' on this cartridge.");
            }
            AllocateBlocks(Sector.Fit(name, Sector.NameLen), data);
            Changed();
        }

        /// <summary>Adds a whole QL file (header and data) to a QL cartridge.</summary>
        public void AddRawFile(string name, byte[] raw)
        {
            if (!IsMdv)
            {
                throw new InvalidOperationException("Only a QL cartridge holds whole QL files.");
            }
            CheckQlName(name);
            if (FindFile(name) >= 0)
            {
                throw new InvalidOperationException($"There is already a file called '{name.Trim()}' on this cartridge.");
            }
            AllocateBlocks(name.Trim(), raw);
            Changed();
        }

        /// <summary>Frees all blocks of a file.</summary>
        public void DeleteFile(int index)
        {
            foreach (int k in FileList[index].SectorList)
            {
                if (k < 0)
                {
                    continue;
                }
                Sectors[k] = new Sector(Sectors[k].HDNUMB, HDNAME) { Modified = true };
            }
            Changed();
        }

        /// <summary>Renames a file. Names must be unique on the cartridge.</summary>
        public void RenameFile(int index, string newName)
        {
            if (IsMdv)
            {
                RenameQlFile(index, newName);
                return;
            }

            newName = CheckName(newName);
            int other = FindFile(newName);
            if (other >= 0 && other != index)
            {
                throw new InvalidOperationException($"There is already a file called '{newName}' on this cartridge.");
            }

            string padded = Sector.Fit(newName, Sector.NameLen);
            foreach (int k in FileList[index].SectorList)
            {
                if (k >= 0)
                {
                    Sectors[k].RECNAM = padded;
                    Sectors[k].FileKey = padded;
                    Sectors[k].Modified = true;
                    Sectors[k].UpdateChecksums();
                }
            }
            Changed();
        }

        /// <summary>Renames the cartridge.</summary>
        public void RenameCartridge(string newName)
        {
            HDNAME = Sector.Fit(CheckName(newName), Sector.NameLen);
            foreach (var s in Sectors)
            {
                s.HDNAME = HDNAME;
                s.Modified = true;
                s.UpdateChecksums();
            }
            Dirty = true;
        }

        /// <summary>
        /// Erases every file and gives the cartridge a new name. Only in memory: the file on disk
        /// changes when the cartridge is saved. Refused for a write-protected cartridge. Keeps the kind (MDR/MDV).
        /// </summary>
        public void Format(string newName)
        {
            if (WriteProtection != 0)
            {
                throw new InvalidOperationException("This cartridge is write-protected and cannot be formatted.");
            }
            New(CheckName(newName), IsMdv);
            Dirty = true;
        }

        /// <summary>The contents of a file: the data (for a QL file, without its 64-byte header).</summary>
        public byte[] GetFileBytes(int index)
        {
            byte[] raw = GetRawFile(index);
            if (!IsMdv)
            {
                return raw;
            }
            byte[] data = new byte[Math.Max(0, raw.Length - QlHeaderLen)];
            Array.Copy(raw, QlHeaderLen, data, 0, data.Length);
            return data;
        }

        /// <summary>The whole file as stored: for a QL file its header and data, for a Spectrum file its data.</summary>
        public byte[] GetRawFile(int index)
        {
            var f = FileList[index];
            if (!f.Complete)
            {
                throw new InvalidDataException($"'{f.DisplayName}' has missing blocks and cannot be read.");
            }

            var ms = new MemoryStream();
            foreach (int k in f.SectorList)
            {
                ms.Write(Sectors[k].DataBlock, 0, Sectors[k].DataLength);
            }
            return ms.ToArray();
        }

        /// <summary>Writes a file's contents (the data) to a file on disk.</summary>
        public void ExportFile(int index, string path)
        {
            File.WriteAllBytes(path, GetFileBytes(index));
        }

        /// <summary>
        /// Replaces the contents of a file, keeping its name (and, for QL, its header). If the new
        /// contents do not fit, the cartridge is left exactly as it was and the exception is thrown.
        /// </summary>
        public void ReplaceFileContent(int index, byte[] data)
        {
            string key = FileList[index].FileName;
            string displayName = FileList[index].DisplayName;
            byte[]? header = null;
            if (IsMdv)
            {
                header = new byte[QlHeaderLen];
                Array.Copy(GetRawFile(index), header, QlHeaderLen);
            }

            var backup = Sectors.Select(s => s.Clone()).ToList();
            bool wasDirty = Dirty;
            try
            {
                if (IsMdv)
                {
                    byte[] raw = new byte[QlHeaderLen + data.Length];
                    Array.Copy(header!, raw, QlHeaderLen);
                    WriteBE32(raw, 0, (uint)raw.Length);          // the QL length includes the header
                    Array.Copy(data, 0, raw, QlHeaderLen, data.Length);
                    DeleteFile(index);
                    AddRawFile(key, raw);
                }
                else
                {
                    DeleteFile(index);
                    AddFileBytes(displayName, data);
                }
            }
            catch
            {
                Sectors = backup;
                PopulateFileList();
                Dirty = wasDirty;
                throw;
            }
        }

        /// <summary>
        /// Validates a Spectrum name (cartridge or file): 1 to 10 printable characters, no leading or trailing spaces.
        /// Returns the name trimmed.
        /// </summary>
        public static string CheckName(string? name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0)
            {
                throw new ArgumentException("The name is empty.");
            }
            if (name.Length > MdrNameMax)
            {
                throw new ArgumentException($"'{name}' has {name.Length} characters; Spectrum Microdrive names are at most {MdrNameMax}.");
            }
            if (name.Any(c => c < 32 || c > 126))
            {
                throw new ArgumentException($"'{name}' contains a character that Microdrive names cannot use.");
            }
            return name;
        }

        /// <summary>Validates a QL file name: 1 to 36 printable characters, no leading or trailing spaces.</summary>
        public static void CheckQlName(string? name)
        {
            string n = name ?? "";
            if (n.Length == 0 || n.Trim().Length == 0)
            {
                throw new ArgumentException("The name is empty.");
            }
            if (n != n.Trim())
            {
                throw new ArgumentException($"'{n}' has leading or trailing spaces.");
            }
            if (n.Length > QlNameMax)
            {
                throw new ArgumentException($"'{n}' has {n.Length} characters; QL names are at most {QlNameMax}.");
            }
            if (n.Any(c => c < 32 || c > 126))
            {
                throw new ArgumentException($"'{n}' contains a character that QL names cannot use.");
            }
        }

        /// <summary>The key a file name has in this cartridge: 10 characters (blank padded) for MDR, the name itself for MDV.</summary>
        private string KeyOf(string name) => IsMdv ? name.Trim() : Sector.Fit(name, Sector.NameLen);

        private void Changed()
        {
            PopulateFileList();
            Dirty = true;
        }

        /// <summary>Puts a file's bytes into free blocks, marking each block with the file's key.</summary>
        private void AllocateBlocks(string key, byte[] content)
        {
            int blocks = Math.Max(1, (content.Length + DataLen - 1) / DataLen);
            var free = Sectors.Where(s => s.IsFree).Take(blocks).ToList();
            if (free.Count < blocks)
            {
                throw new InvalidOperationException(
                    $"'{key.Trim()}' needs {blocks} blocks but only {FreeBlockCount} are free on this cartridge.");
            }

            string padded = Sector.Fit(key, Sector.NameLen);
            for (int k = 0; k < blocks; k++)
            {
                bool last = k == blocks - 1;
                int len = last ? content.Length - k * DataLen : DataLen;
                var s = free[k];
                s.DataBlock = new byte[DataLen];
                Array.Copy(content, k * DataLen, s.DataBlock, 0, len);
                s.RECLEN = new[] { (byte)(len & 0xFF), (byte)(len >> 8) };
                s.RECFLG = (byte)(last ? 0x02 : 0x00);
                s.RECNUM = (byte)k;
                s.RECNAM = padded;
                s.FileKey = key;
                s.Modified = true;
                s.UpdateChecksums();
            }
        }

        private void RenameQlFile(int index, string newName)
        {
            CheckQlName(newName);
            newName = newName.Trim();
            int other = FindFile(newName);
            if (other >= 0 && other != index)
            {
                throw new InvalidOperationException($"There is already a file called '{newName}' on this cartridge.");
            }

            // the new name goes into the QL header; the rest of the file is kept as it is
            byte[] raw = GetRawFile(index);
            byte[] nameBytes = Encoding.Latin1.GetBytes(newName);
            WriteBE16(raw, 14, (ushort)nameBytes.Length);
            Array.Clear(raw, 16, 36);
            Array.Copy(nameBytes, 0, raw, 16, nameBytes.Length);

            var backup = Sectors.Select(s => s.Clone()).ToList();
            bool wasDirty = Dirty;
            try
            {
                DeleteFile(index);
                AddRawFile(newName, raw);
            }
            catch
            {
                Sectors = backup;
                PopulateFileList();
                Dirty = wasDirty;
                throw;
            }
        }

        /// <summary>
        /// Rebuilds the file list. Each file starts at an EOF block; its other blocks are found by
        /// key and sequence number among the used blocks (free blocks keep old names, so they are skipped).
        /// </summary>
        private void PopulateFileList()
        {
            FileList = new List<MDFile>();
            for (int i = 0; i < Sectors.Count; i++)
            {
                var eof = Sectors[i];
                if (!eof.IsEof || eof.DataLength == 0)
                {
                    continue;   // not the end of a file (an EOF block with RECLEN 0 is an unusable block)
                }

                var list = new int[eof.RECNUM + 1];
                bool complete = true;
                for (int n = 0; n < list.Length; n++)
                {
                    list[n] = -1;
                    for (int k = 0; k < Sectors.Count; k++)
                    {
                        var s = Sectors[k];
                        if (!s.IsFree && s.RECNUM == n && s.FileKey == eof.FileKey)
                        {
                            list[n] = k;
                            break;
                        }
                    }
                    if (list[n] < 0)
                    {
                        complete = false;
                    }
                }

                int size = list.Where(k => k >= 0).Sum(k => Sectors[k].DataLength);
                if (IsMdv)
                {
                    size = Math.Max(0, size - QlHeaderLen);   // the size shown is the data, as for MDR
                }
                FileList.Add(new MDFile
                {
                    FileName = eof.FileKey,
                    FileSize = size,
                    SectorList = list,
                    Complete = complete,
                });
            }
        }

        private static void WriteBE16(byte[] b, int at, ushort v)
        {
            b[at] = (byte)(v >> 8);
            b[at + 1] = (byte)(v & 0xFF);
        }

        private static void WriteBE32(byte[] b, int at, uint v)
        {
            b[at] = (byte)(v >> 24);
            b[at + 1] = (byte)(v >> 16);
            b[at + 2] = (byte)(v >> 8);
            b[at + 3] = (byte)v;
        }
    }
}
