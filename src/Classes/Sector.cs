using System.Text;

namespace MDRed.Classes
{
    /// <summary>
    /// One 543-byte block of a Microdrive image: header block (15 bytes), record descriptor
    /// (15 bytes) and data block (512 bytes plus its checksum). The layout is described at the
    /// end of this file.
    /// </summary>
    public class Sector
    {
        public const int DataLen = 512;
        public const int NameLen = 10;

        // Header block
        public byte HDFLAG { get; set; } = 1;          // always 1: header block
        public byte HDNUMB { get; set; }               // sector number, 254 down to 1
        public byte[] Unused { get; set; } = new byte[2];
        public string HDNAME { get; set; } = "";       // cartridge name, 10 characters, blank padded
        public byte HDCHK { get; set; }                // checksum of the 14 bytes above

        // Record descriptor
        public byte RECFLG { get; set; }               // bit 1 set = EOF (last) block of a file
        public byte RECNUM { get; set; }               // block sequence number of the file, from 0
        public byte[] RECLEN { get; set; } = new byte[2]; // data length, LSB first
        public string RECNAM { get; set; } = "";       // file name, 10 characters, blank padded
        public byte DESCHK { get; set; }               // checksum of the 14 bytes above

        // Data block
        public byte[] DataBlock { get; set; } = new byte[DataLen];
        public byte DCHK { get; set; }                 // checksum of all 512 data bytes

        /// <summary>True when the block was changed in this session; its checksums are recalculated on save.</summary>
        public bool Modified { get; set; }

        /// <summary>
        /// The file this block belongs to, used to find a file's blocks. For MDR it is RECNAM (10 characters);
        /// for MDV it is the full QL name, which can be longer. Not part of the MDR bytes.
        /// </summary>
        public string FileKey { get; set; } = "";

        public Sector()
        {
        }

        /// <summary>A free block: no data, no file, erased data bytes (0xFC).</summary>
        public Sector(byte hdnumb, string cartName)
        {
            HDNUMB = hdnumb;
            HDNAME = Fit(cartName, NameLen);
            RECNAM = Fit("", NameLen);
            DataBlock = Enumerable.Repeat((byte)0xFC, DataLen).ToArray();
            UpdateChecksums();
        }

        /// <summary>Number of data bytes in this block (0 for a free block), never more than 512.</summary>
        public int DataLength => Math.Min(RECLEN[0] | (RECLEN[1] << 8), DataLen);

        /// <summary>True for the last block of a file.</summary>
        public bool IsEof => (RECFLG & 0x02) != 0;

        /// <summary>A free block has no data and is not an EOF block.</summary>
        public bool IsFree => !IsEof && DataLength == 0;

        /// <summary>True when all three stored checksums match the block contents.</summary>
        public bool ChecksumsOk =>
            HDCHK == CalculateHeaderChecksum() &&
            DESCHK == CalculateDescriptorChecksum() &&
            DCHK == CalculateDataBlockChecksum();

        public void UpdateChecksums()
        {
            HDCHK = CalculateHeaderChecksum();
            DESCHK = CalculateDescriptorChecksum();
            DCHK = CalculateDataBlockChecksum();
        }

        /// <summary>Checksum of the first 14 bytes of the header block (sum of bytes modulo 255).</summary>
        public byte CalculateHeaderChecksum()
        {
            int sum = HDFLAG + HDNUMB + Unused[0] + Unused[1];
            sum += NameBytes(HDNAME).Sum(b => (int)b);
            return (byte)(sum % 255);
        }

        /// <summary>Checksum of the first 14 bytes of the record descriptor.</summary>
        public byte CalculateDescriptorChecksum()
        {
            int sum = RECFLG + RECNUM + RECLEN[0] + RECLEN[1];
            sum += NameBytes(RECNAM).Sum(b => (int)b);
            return (byte)(sum % 255);
        }

        /// <summary>Checksum of the 512-byte data block.</summary>
        public byte CalculateDataBlockChecksum()
        {
            int sum = 0;
            foreach (byte b in DataBlock)
            {
                sum += b;
            }
            return (byte)(sum % 255);
        }

        public Sector Clone() => new Sector
        {
            HDFLAG = HDFLAG,
            HDNUMB = HDNUMB,
            Unused = (byte[])Unused.Clone(),
            HDNAME = HDNAME,
            HDCHK = HDCHK,
            RECFLG = RECFLG,
            RECNUM = RECNUM,
            RECLEN = (byte[])RECLEN.Clone(),
            RECNAM = RECNAM,
            DESCHK = DESCHK,
            DataBlock = (byte[])DataBlock.Clone(),
            DCHK = DCHK,
            Modified = Modified,
            FileKey = FileKey,
        };

        /// <summary>Pads with spaces or cuts a name to exactly <paramref name="length"/> characters.</summary>
        public static string Fit(string? s, int length)
        {
            s ??= "";
            return s.Length > length ? s[..length] : s.PadRight(length);
        }

        /// <summary>The bytes of a name as stored on the cartridge (10 bytes, Latin-1).</summary>
        public static byte[] NameBytes(string? s) => Encoding.Latin1.GetBytes(Fit(s, NameLen));
    }

    /*
       MDR Format

      ZX Microdrive cartridge file format. The following information is adapted from documentation supplied with Carlo Delhez
      ' Spectrum emulator (Spectator - this emulator is no longer maintained by the author) for the Sinclair QL.
      It can also be found in the 'Spectrum Microdrive Book' by Dr. Ian Logan (co-author of the 'Complete Spectrum ROM Disassembly',
      and author of the Microdrive software.)

      A cartridge file contains 254 'sectors' of 543 bytes each, and a final byte flag which is non-zero is the cartridge
      is write protected, so the total length is 137923 bytes. On the cartridge tape, after a GAP of some time the ZX Interface
      I writes 10 zeros and 2 FF bytes (the preamble), and then a fifteen byte header-block-with-checksum. After another GAP,
      it writes a preamble again, with a 15-byte record-descriptor-with-checksum (which has a structure very much like the header block),
      immediately followed by the data block of 512 bytes, and a final checksum of those 512 bytes.
      The preamble is used by the ZX Interface I hardware to synchronise, and is not explicitly used by the software.
      The preamble is not saved to the microdrive file:

          Offset Length Name    Contents
          ------------------------------
            0      1   HDFLAG   Value 1, to indicate header block  *See note.
            1      1   HDNUMB   sector number (values 254 down to 1)
            2      2            not used (and of undetermined value)
            4     10   HDNAME   microdrive cartridge name (blank padded)
           14      1   HDCHK    header checksum (of first 14 bytes)

           15      1   RECFLG   - bit 0: always 0 to indicate record block
                                - bit 1: set for the EOF block
                                - bit 2: reset for a PRINT file
                                - bits 3-7: not used (value 0)

           16      1   RECNUM   data block sequence number (value starts at 0)
           17      2   RECLEN   data block length (<=512, LSB first)
           19     10   RECNAM   filename (blank padded)
           29      1   DESCHK   record descriptor checksum (of previous 14 bytes)
           30    512            data block
          542      1   DCHK     data block checksum (of all 512 bytes of data
                                block, even when not all bytes are used)
          ---------
          254 times
      (Actually, this information is 'transparent' to the emulator. All it does is store 2 times
      254 blocks in the .mdr file as it is OUTed, alternatingly of length 15 and 528 bytes.
      The emulator does check checksums, see below; the other fields are dealt with by the emulated Interface I software.)
      A used record block is either an EOF block (bit 1 of RECFLG is 1) or contains 512 bytes of data
      (RECLEN=512, i.e. bit 1 of MSB is 1). An empty record block has a zero in bit 1 of RECFLG and also RECLEN=0.
      An unusable block (as determined by the FORMAT command) is an EOF block with RECLEN=0.
      The three checksums are calculated by adding all the bytes together modulo 255; this will never produce a checksum of 255.
      Possibly, this is the value that is read by the ZX Interface I if there's no or bad data on the tape.
      In normal operation, all first-fifteen-byte blocks of each header or record block will have the right checksum.
      If the checksum is incorrect, the block will be treated as a GAP. For instance,
      if you type OUT 239,0 on a normal Spectrum with ZX Interface I, the microdrive motor starts running and the
      cartridge will be erased completely in 7 seconds. CAT 1 will respond with 'microdrive not ready'.
      Warajevo uses basically the same format, but ignores the 'read-only' final byte (it obtains this information
      from the file attributes), and also the files do not have to contain all 254 sectors.
      Note: This is not strictly correct; it is not set to 1 - only bit 0 is set which would give the value 1 if the
      location previously held 0 or 1. Also, please be aware that if you format if you FORMAT cartridges after the NEW command,
      then the channel is created in an area where the bytes have been set to zero. If you FORMAT cartridges
      with a BASIC program in memory then the channel is created where the BASIC was and so these bits and bytes show through.
       */
}
