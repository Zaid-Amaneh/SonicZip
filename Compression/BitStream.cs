namespace SonicZip.Compression;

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
