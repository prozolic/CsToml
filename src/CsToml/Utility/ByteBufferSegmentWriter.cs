using System.Buffers;
using System.Runtime.InteropServices;

namespace CsToml.Utility;

internal sealed class ByteBufferSegmentWriter : IBufferWriter<byte>, IDisposable
{
    private struct ByteBufferSegment
    {
        private byte[] buffer;
        private int written;

        public readonly int BufferSize => buffer.Length;

        public readonly int FreeSize => buffer.Length - written;

        public readonly int WrittenSize => written;

        public readonly ReadOnlySpan<byte> WrittenSpan => buffer.AsSpan(0, written);

        public readonly ReadOnlyMemory<byte> WrittenMemory => buffer.AsMemory(0, written);

        public ByteBufferSegment(int capacity)
        {
            buffer = ArrayPool<byte>.Shared.Rent(capacity);
            written = 0;
        }

        public readonly Span<byte> GetSpan()
            => buffer.AsSpan(written);

        public readonly Memory<byte> GetMemory()
            => buffer.AsMemory(written);

        public void Advance(int count)
            => written += count;

        public void Return()
        {
            ArrayPool<byte>.Shared.Return(buffer);
            written = 0;
        }
    }

    private const int DefaultBufferSize = 65536; // 64K
    private List<ByteBufferSegment> segments;
    private ByteBufferSegment currentSegment;
    private int segmentSize;

    public ByteBufferSegmentWriter()
    {
        segments = new List<ByteBufferSegment>();
        currentSegment = new ByteBufferSegment(DefaultBufferSize);
        segmentSize = DefaultBufferSize;
    }

    public void Advance(int count)
    {
        currentSegment.Advance(count);
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        if (sizeHint > currentSegment.FreeSize)
        {
            segments.Add(currentSegment);

            if (sizeHint > segmentSize)
            {
                currentSegment = new ByteBufferSegment(sizeHint);
                segmentSize = currentSegment.BufferSize;
            }
            else
            {
                segmentSize = Math.Min(segmentSize * 2, Array.MaxLength);
                currentSegment = new ByteBufferSegment(segmentSize);
            }
        }

        return currentSegment.GetMemory();
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        if (sizeHint > currentSegment.FreeSize)
        {
            segments.Add(currentSegment);

            if (sizeHint > segmentSize)
            {
                currentSegment = new ByteBufferSegment(sizeHint);
                segmentSize = currentSegment.BufferSize;
            }
            else
            {
                segmentSize = Math.Min(segmentSize * 2, Array.MaxLength);
                currentSegment = new ByteBufferSegment(segmentSize);
            }
        }

        return currentSegment.GetSpan();
    }

    public void Dispose()
        => Return();

    public void Return()
    {
        foreach (var segment in CollectionsMarshal.AsSpan(segments))
        {
            segment.Return();
        }
        segments.Clear();
        currentSegment.Return();
    }

    public void WriteTo<TByteWriter>(TByteWriter writer)
        where TByteWriter : IByteWriter
    {
        foreach (var segment in CollectionsMarshal.AsSpan(segments))
        {
            if (segment.WrittenSize > 0)
            {
                writer.Write(segment.WrittenSpan);
                writer.Flush();
            }
        }

        if (currentSegment.WrittenSize > 0)
        {
            writer.Write(currentSegment.WrittenSpan);
            writer.Flush();
        }
    }

    public async ValueTask WriteToAsync<TByteWriter>(TByteWriter writer, bool configureAwait, CancellationToken cancellationToken)
        where TByteWriter : IByteWriter
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var segment in segments)
        {
            if (segment.WrittenSize > 0)
            {
                await writer.WriteAsync(segment.WrittenMemory, configureAwait, cancellationToken).ConfigureAwait(configureAwait);
                writer.Flush();
            }
        }

        if (currentSegment.WrittenSize > 0)
        {
            await writer.WriteAsync(currentSegment.WrittenMemory, configureAwait, cancellationToken).ConfigureAwait(configureAwait);
            writer.Flush();
        }
    }

    public ReadOnlySequence<byte> CreateReadOnlySequence()
    {
        ByteSequenceSegment? startSegment = null;
        ByteSequenceSegment? endSegment = null;
        foreach (var segment in CollectionsMarshal.AsSpan(segments))
        {
            Append(ref startSegment, ref endSegment, segment);
        }
        Append(ref startSegment, ref endSegment, currentSegment);

        if (startSegment == null)
        {
            return ReadOnlySequence<byte>.Empty;
        }

        return new ReadOnlySequence<byte>(startSegment, 0, endSegment!, endSegment!.Length);

        static void Append(ref ByteSequenceSegment? startSegment, ref ByteSequenceSegment? endSegment, in ByteBufferSegment segment)
        {
            if (segment.WrittenSize == 0)
            {
                return;
            }

            if (endSegment == null)
            {
                startSegment = endSegment = new ByteSequenceSegment(segment.WrittenMemory);
            }
            else
            {
                endSegment = endSegment.AddNext(segment.WrittenMemory);
            }
        }
    }
}
