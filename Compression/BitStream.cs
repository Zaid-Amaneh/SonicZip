namespace SonicZip.Compression;

/// <summary>
/// Writes variable-width (1–32 bit) unsigned integer codes into a byte buffer,
/// MSB-first (the most-significant bit of each code is written first, and bits
/// fill each byte from bit 7 down to bit 0). Matches <see cref="BitReader"/>.
///
/// DM/ADM only needed 1-bit packing (done inline). DPCM emits multi-bit codes,
/// so it needs a general packer.
/// </summary>
internal sealed class BitWriter
{
    private readonly List<byte> _bytes;
    private int _buffer;   // accumulates up to 8 bits
    private int _count;    // how many bits currently in _buffer

    public BitWriter(int estimatedBitCount = 0)
    {
        _bytes = new List<byte>(estimatedBitCount > 0 ? (estimatedBitCount + 7) / 8 : 16);
    }

    public void Write(int value, int numBits)
    {
        for (int b = numBits - 1; b >= 0; b--)
        {
            _buffer = (_buffer << 1) | ((value >> b) & 1);
            if (++_count == 8)
            {
                _bytes.Add((byte)_buffer);
                _buffer = 0;
                _count = 0;
            }
        }
    }

    /// <summary>Flushes any partial final byte (zero-padded on the right) and returns the buffer.</summary>
    public byte[] ToArray()
    {
        if (_count > 0)
        {
            _bytes.Add((byte)(_buffer << (8 - _count)));
            _buffer = 0;
            _count = 0;
        }
        return _bytes.ToArray();
    }
}

/// <summary>
/// Reads variable-width codes written by <see cref="BitWriter"/> (MSB-first).
/// Reading past the end of the buffer yields 0 bits (covers the zero-padded tail).
/// </summary>
internal sealed class BitReader
{
    private readonly byte[] _data;
    private int _pos; // absolute bit position

    public BitReader(byte[] data) => _data = data;

    public int Read(int numBits)
    {
        int value = 0;
        for (int i = 0; i < numBits; i++)
        {
            int byteIndex = _pos >> 3;
            int bitIndex = 7 - (_pos & 7);
            int bit = byteIndex < _data.Length ? (_data[byteIndex] >> bitIndex) & 1 : 0;
            value = (value << 1) | bit;
            _pos++;
        }
        return value;
    }
}
