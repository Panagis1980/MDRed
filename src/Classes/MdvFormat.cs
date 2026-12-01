using System.Text;

namespace MDRed.Classes
{
    /// <summary>
    /// Writes a cartridge as a QL Microdrive image (.mdv), the format used by the Sinclair QL emulators.
    /// Follows the protocol of tools\software\MicroDriveTools (MicroDriveCartridge.SaveMDV and the
    /// sector map, directory and file classes), and was checked against the sample images in
    /// tools\software\TestTools with tools\mdv_check.py.
    ///
    /// Layout: 255 sectors of 686 bytes, numbered 0-254. Each sector is
    ///   12 bytes preamble (last two FF FF), 16 bytes header, 12 bytes preamble, 612 bytes record, 34 bytes pad.
    ///   Header: flag FF, sector number, medium name (10), medium id (2, big-endian), checksum (2, little-endian).
    ///   Record: file number, file block, header checksum (2), preamble (8), data (512), data checksum (2),
    ///   84 filler bytes (AA 55 ...), filler checksum 3B19. Checksums are the byte sum plus 0F0F.
    /// Sector 0 is the map: for each sector a (file number, file block) pair. File 0 is the directory:
    /// a 64-byte entry per file. Every file starts with a 64-byte QL header (length, type, name, dates),
    /// and its first block holds that header followed by the data.
    /// </summary>
    public static class MdvFormat
    {
        public const int SectorSize = 686;
        public const int SectorCount = 255;
        public const int ImageSize = SectorSize * SectorCount;   // 174930

        /// <summary>Data blocks the format can hold: sector 0 is the map and sector 254 is flagged damaged, as the tools do.</summary>
        public const int UsableBlocks = SectorCount - 2;

        private const int QlHeaderSize = 64;
        private const int BlockData = 512;
        private const int MaxFiles = 200;

        private const byte MapFile = 0xF8;
        private const byte FreeSector = 0xFD;
        private const byte DamagedSector = 0xFF;

        private const int FirstSector = 245;   // where allocation starts (the tool's default)
        private const int Spacing = 13;        // next block is 13 sectors lower, wrapping (the tool's "Spaced" strategy)

        /// <summary>
        /// Saves the cartridge as an MDV image. Returns the number of files and data blocks written.
        /// Throws InvalidOperationException (with the reason) when the cartridge cannot be expressed in MDV.
        /// </summary>
        public static (int Files, int Blocks) Save(MDCartridge cart, string path)
        {
            // 1. the files, as QL files: 64-byte header plus data
            var names = new List<string>();
            var qlFiles = new List<byte[]>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < cart.FileList.Count; i++)
            {
                var f = cart.FileList[i];
                if (!f.Complete)
                {
                    throw new InvalidOperationException($"'{f.DisplayName}' has missing blocks and cannot be saved as MDV.");
                }
                string ql = cart.QlNameOf(i);
                if (!seen.Add(ql))
                {
                    throw new InvalidOperationException(
                        $"'{f.DisplayName}' would have the same name as another file in MDV ('{ql}').");
                }
                names.Add(ql);
                // a QL cartridge keeps each file as it is (header and data); a new file gets a header now
                qlFiles.Add(cart.IsMdv ? cart.GetRawFile(i) : QlFile(ql, cart.GetFileBytes(i)));
            }
            if (qlFiles.Count > MaxFiles)
            {
                throw new InvalidOperationException($"The MDV format holds up to {MaxFiles} files; this cartridge has {qlFiles.Count}.");
            }

            // 2. the directory: file 0, a 64-byte entry for the directory and for each file
            byte[] directory = new byte[(qlFiles.Count + 1) * QlHeaderSize];
            WriteBE32(directory, 0, (uint)directory.Length);
            for (int i = 0; i < qlFiles.Count; i++)
            {
                byte[] entry = new byte[QlHeaderSize];
                Array.Copy(qlFiles[i], entry, QlHeaderSize);
                WriteBE32(entry, 60, 0);   // backup date is 0 in the directory (the tool's AddFile)
                Array.Copy(entry, 0, directory, (i + 1) * QlHeaderSize, QlHeaderSize);
            }

            // 3. split everything into 512-byte blocks: directory first (file 0), then files 1..n
            var blocks = new List<(int File, int Block, byte[] Data)>();
            AddBlocks(blocks, 0, directory);
            for (int i = 0; i < qlFiles.Count; i++)
            {
                AddBlocks(blocks, i + 1, qlFiles[i]);
            }
            if (blocks.Count > UsableBlocks)
            {
                throw new InvalidOperationException(
                    $"The MDV format holds {UsableBlocks} data blocks; this cartridge needs {blocks.Count} " +
                    "(each file adds a 64-byte QL header). Remove files or save as MDR.");
            }

            // 4. the map and the allocation of blocks to sectors
            var map = new (byte File, byte Block)[SectorCount];
            for (int s = 0; s < SectorCount; s++)
            {
                map[s] = (FreeSector, 0);
            }
            map[0] = (MapFile, 0);
            map[254] = (DamagedSector, 0);

            var sectorOf = new int[blocks.Count];
            int current = FirstSector;
            for (int b = 0; b < blocks.Count; b++)
            {
                if (b > 0)
                {
                    current = NextFree(map, current);
                }
                sectorOf[b] = current;
                map[current] = ((byte)blocks[b].File, (byte)blocks[b].Block);
            }
            // the last allocated sector is the next free one (the tools write it this way); the last used if none is left
            int lastAllocated = blocks.Count == 0 ? FirstSector : TryNextFree(map, current, out int next) ? next : current;

            // 5. the sector contents
            // every sector starts as the empty record of the tools (file number FD, filler data);
            // sector 0 is the map, and each allocated block replaces its sector's record
            byte[][] records = new byte[SectorCount][];
            for (int s = 0; s < SectorCount; s++)
            {
                records[s] = Record(FreeSector, 0, null);
            }
            records[0] = Record(MapFile, 0, MapBlock(map, lastAllocated));
            for (int b = 0; b < blocks.Count; b++)
            {
                records[sectorOf[b]] = Record((byte)blocks[b].File, (byte)blocks[b].Block, blocks[b].Data);
            }

            // 6. write the image: sector 0 first, then 254 down to 1 (as the tool's SaveMDV)
            ushort mediumId = (ushort)Random.Shared.Next(0, 0x10000);
            byte[] medium = Sector.NameBytes(cart.HDNAME);
            var image = new byte[ImageSize];
            int at = 0;
            foreach (int s in new[] { 0 }.Concat(Enumerable.Range(1, 254).Reverse()))
            {
                WriteSlot(image, at, (byte)s, medium, mediumId, records[s]);
                at += SectorSize;
            }

            string temp = path + ".tmp";
            File.WriteAllBytes(temp, image);
            File.Move(temp, path, true);
            return (qlFiles.Count, blocks.Count);
        }

        /// <summary>The contents of an MDV image: the medium name, the files as whole QL files (header and data) and what could not be read.</summary>
        public sealed record MdvContents(string Medium, List<(string Name, byte[] Raw)> Files, List<string> Warnings);

        /// <summary>
        /// Reads an MDV image: sector 0 is the map, file 0 the directory, and each file's blocks are found
        /// through the map. Only the data is kept; the QL header of each file gives its name and length.
        /// </summary>
        public static MdvContents Read(string path)
        {
            byte[] d = File.ReadAllBytes(path);
            if (d.Length != ImageSize)
            {
                throw new InvalidDataException(
                    $"'{Path.GetFileName(path)}' is not a QL MDV image: {d.Length} bytes, expected {ImageSize}.");
            }

            var warnings = new List<string>();
            var sectorRecord = new (byte File, byte Block, byte[] Data)?[SectorCount];
            string medium = "";
            for (int i = 0; i < SectorCount; i++)
            {
                int o = i * SectorSize;
                byte flag = d[o + 12];
                if (flag == 0x00)
                {
                    continue;   // unwritten slot
                }
                if (flag != 0xFF)
                {
                    warnings.Add($"slot {i}: header flag {flag:X2} (expected FF)");
                }
                int sn = d[o + 13];
                if (sn >= SectorCount)
                {
                    warnings.Add($"slot {i}: sector number {sn} out of range");
                    continue;
                }
                if (sectorRecord[sn] != null)
                {
                    warnings.Add($"sector {sn} appears twice; the first is used");
                    continue;
                }
                int rec = o + 40;
                sectorRecord[sn] = (d[rec], d[rec + 1], d[(rec + 12)..(rec + 524)]);
                if (sn == 0)
                {
                    medium = Encoding.Latin1.GetString(d, o + 14, Sector.NameLen).TrimEnd();
                }
            }

            if (sectorRecord[0] == null)
            {
                throw new InvalidDataException($"'{Path.GetFileName(path)}' has no sector 0 (the map).");
            }

            byte[] map = sectorRecord[0]!.Value.Data;
            var pairs = new (byte File, byte Block)[SectorCount];
            for (int s = 0; s < SectorCount; s++)
            {
                pairs[s] = (map[2 * s], map[2 * s + 1]);
            }

            // the sectors of a file, in file block order
            List<byte[]> Blocks(byte fileNo)
            {
                var found = new List<(byte Block, int Sector)>();
                for (int s = 1; s < SectorCount; s++)
                {
                    if (pairs[s].File == fileNo)
                    {
                        found.Add((pairs[s].Block, s));
                    }
                }
                var result = new List<byte[]>();
                foreach (var (block, s) in found.OrderBy(f => f.Block))
                {
                    if (sectorRecord[s] == null)
                    {
                        warnings.Add($"file {fileNo}: block {block} is on sector {s}, which is not written");
                        continue;
                    }
                    result.Add(sectorRecord[s]!.Value.Data);
                }
                return result;
            }

            var directory = Blocks(0).SelectMany(b => b).ToArray();
            var files = new List<(string Name, byte[] Raw)>();
            for (int n = 1; n < directory.Length / 64 && n < 256; n++)
            {
                var blocks = Blocks((byte)n);
                if (blocks.Count == 0)
                {
                    continue;   // unused directory entry
                }
                byte[] body = blocks.SelectMany(b => b).ToArray();
                int length = (int)(((uint)body[0] << 24) | ((uint)body[1] << 16) | ((uint)body[2] << 8) | body[3]);
                int nameLength = Math.Min(36, (body[14] << 8) | body[15]);
                string name = Encoding.Latin1.GetString(body, 16, nameLength);
                if (length < QlHeaderSize)
                {
                    warnings.Add($"'{name}': QL length {length} is too short; skipped");
                    continue;
                }
                if (length > body.Length)
                {
                    warnings.Add($"'{name}': QL length {length} is more than its {body.Length} bytes; truncated");
                }
                // the whole QL file: its header (name, dates, type) and its data, as stored
                byte[] raw = new byte[Math.Min(length, body.Length)];
                Array.Copy(body, 0, raw, 0, raw.Length);
                files.Add((name, raw));
            }

            return new MdvContents(medium, files, warnings);
        }

        /// <summary>The QL name of a file: the QL tools turn '.' into '_'.</summary>
        public static string QlName(string name) => name.Replace('.', '_');

        private static void AddBlocks(List<(int File, int Block, byte[] Data)> blocks, int file, byte[] content)
        {
            int count = (content.Length + BlockData - 1) / BlockData;
            for (int b = 0; b < count; b++)
            {
                byte[] data = new byte[BlockData];
                int len = Math.Min(BlockData, content.Length - b * BlockData);
                Array.Copy(content, b * BlockData, data, 0, len);
                blocks.Add((file, b, data));
            }
        }

        /// <summary>A whole QL file: the 64-byte QL file header followed by the data.</summary>
        public static byte[] QlFile(string name, byte[] data)
        {
            byte[] file = new byte[QlHeaderSize + data.Length];
            WriteBE32(file, 0, (uint)file.Length);             // length, including this header
            // [4] access 0, [5] type 0 (data file), [6..13] data space and extra info 0
            WriteBE16(file, 14, (ushort)name.Length);          // name length
            byte[] nameBytes = Encoding.Latin1.GetBytes(name);
            Array.Copy(nameBytes, 0, file, 16, Math.Min(36, nameBytes.Length));
            WriteBE32(file, 60, 3);                            // backup date, as the tool's MicroDriveFile sets it
            Array.Copy(data, 0, file, QlHeaderSize, data.Length);
            return file;
        }

        private static byte[] MapBlock(IReadOnlyList<(byte File, byte Block)> map, int lastAllocated)
        {
            byte[] data = new byte[BlockData];
            for (int s = 0; s < SectorCount; s++)
            {
                data[2 * s] = map[s].File;
                data[2 * s + 1] = map[s].Block;
            }
            data[510] = 0x01;
            data[511] = (byte)lastAllocated;
            return data;
        }

        /// <summary>The 612-byte record of a sector. Null data gives the empty record (AA 55 filler).</summary>
        private static byte[] Record(byte file, byte block, byte[]? data)
        {
            byte[] rec = new byte[612];
            rec[0] = file;
            rec[1] = block;
            WriteLE16(rec, 2, Checksum(rec, 0, 2));
            rec[4 + 6] = 0xFF;                                  // preamble bytes 6 and 7 are FF in every record
            rec[4 + 7] = 0xFF;
            byte[] body = data ?? Filler(BlockData);
            Array.Copy(body, 0, rec, 12, BlockData);
            WriteLE16(rec, 524, Checksum(rec, 12, BlockData));
            for (int i = 0; i < 84; i++)
            {
                rec[526 + i] = (byte)(i % 2 == 0 ? 0xAA : 0x55);
            }
            WriteLE16(rec, 610, 0x3B19);
            return rec;
        }

        private static byte[] Filler(int length)
        {
            byte[] f = new byte[length];
            for (int i = 0; i < length; i++)
            {
                f[i] = (byte)(i % 2 == 0 ? 0xAA : 0x55);
            }
            return f;
        }

        private static void WriteSlot(byte[] image, int at, byte sectorNumber, byte[] medium, ushort mediumId, byte[] record)
        {
            // preamble (12): the last two bytes FF FF
            WritePreamble(image, at);

            // header (16)
            int h = at + 12;
            image[h] = 0xFF;
            image[h + 1] = sectorNumber;
            Array.Copy(medium, 0, image, h + 2, 10);
            image[h + 12] = (byte)(mediumId >> 8);
            image[h + 13] = (byte)(mediumId & 0xFF);
            WriteLE16(image, h + 14, Checksum(image, h, 14));

            WritePreamble(image, at + 28);

            // record (612) and pad (34)
            Array.Copy(record, 0, image, at + 40, 612);
            for (int i = 0; i < 34; i++)
            {
                image[at + 652 + i] = (byte)'Z';
            }
        }

        private static void WritePreamble(byte[] image, int at)
        {
            Array.Clear(image, at, 12);
            image[at + 10] = 0xFF;
            image[at + 11] = 0xFF;
        }

        private static int NextFree(IReadOnlyList<(byte File, byte Block)> map, int from)
        {
            if (TryNextFree(map, from, out int next))
            {
                return next;
            }
            throw new InvalidOperationException(
                $"No free sector left in the MDV format after {UsableBlocks} blocks.");
        }

        /// <summary>The tool's search: from (sector - 13) downwards, wrapping at 255, for a free sector.</summary>
        private static bool TryNextFree(IReadOnlyList<(byte File, byte Block)> map, int from, out int sector)
        {
            int s = from - Spacing;
            for (int i = 0; i < SectorCount; i++)
            {
                if (s < 0)
                {
                    s += SectorCount;
                }
                if (map[s].File == FreeSector)
                {
                    sector = s;
                    return true;
                }
                s--;
            }
            sector = -1;
            return false;
        }

        private static ushort Checksum(byte[] data, int offset, int length)
        {
            int sum = 0;
            for (int i = 0; i < length; i++)
            {
                sum += data[offset + i];
            }
            return (ushort)((sum + 0x0F0F) & 0xFFFF);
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

        private static void WriteLE16(byte[] b, int at, ushort v)
        {
            b[at] = (byte)(v & 0xFF);
            b[at + 1] = (byte)(v >> 8);
        }
    }
}
