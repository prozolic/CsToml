using CsToml.Error;
using CsToml.Extension;
using CsToml.Utility;
using CsToml.Values;
using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Unicode;

namespace CsToml;

internal enum ReadKeyResult : byte
{
    Failed = 0,
    FoundEqual = 1,
    FoundDot = 2,
}

[StructLayout(LayoutKind.Auto)]
internal ref struct CsTomlReader
{
    private const int StackMaxDepth = CsTomlSerializerOptions.DefaultMaxDepth;
    private Utf8SequenceReader sequenceReader;
    private readonly TomlSpec spec;
    private readonly int maxDepth;

    public long LineNumber { get; private set; }

    [DebuggerStepThrough]
    public CsTomlReader(ref Utf8SequenceReader sequenceReader, CsTomlSerializerOptions options)
    {
        this.sequenceReader = sequenceReader;
        this.spec = options.Spec;
        this.maxDepth = options.MaxDepth;
        LineNumber = 1;
    }

    public TomlString ReadComment()
    {
        Advance(1); // #

        if (TryGetCommentInCurrentSpan(out var comment))
        {
            Advance(comment.Length);
            if (!Utf8.IsValid(comment))
                ExceptionHelper.ThrowInvalidCodePoints();

            return TomlStringHelper.Parse<TomlUnquotedString>(comment);
        }

        return ReadCommentSlow();
    }

    public void SkipComment()
    {
        Advance(1); // #

        if (TryGetCommentInCurrentSpan(out var comment))
        {
            Advance(comment.Length);
            if (!Utf8.IsValid(comment))
            {
                ExceptionHelper.ThrowInvalidCodePoints();
            }

            return;
        }

        SkipCommentSlow();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetCommentInCurrentSpan(out ReadOnlySpan<byte> comment)
    {
        var unreadSpan = sequenceReader.UnreadSpan;
        var index = unreadSpan.IndexOfAny(TomlCodes.ControlChars);
        if ((uint)index < (uint)unreadSpan.Length)
        {
            var ch = unreadSpan[index];
            if (!TomlCodes.IsLf(ch))
            {
                if (TomlCodes.IsCr(ch))
                {
                    var next = index + 1;
                    if ((uint)next < (uint)unreadSpan.Length)
                    {
                        if (TomlCodes.IsLf(unreadSpan[next]))
                            goto FOUND;
                    }
                    else if (sequenceReader.Remaining != unreadSpan.Length)
                    {
                        goto NEXT_SEGMENT;
                    }
                }
                Advance(index);
                ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
            }

        FOUND:
            comment = unreadSpan.Slice(0, index);
            return true;
        }

        if (sequenceReader.Remaining == unreadSpan.Length)
        {
            comment = unreadSpan;
            return true;
        }

    NEXT_SEGMENT:
        comment = default;
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlString ReadCommentSlow()
    {
        var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
        try
        {
            while (Peek())
            {
                var unreadSpan = sequenceReader.UnreadSpan;
                var index = unreadSpan.IndexOfAny(TomlCodes.ControlChars);
                if ((uint)index < (uint)unreadSpan.Length)
                {
                    bufferWriter.Write(unreadSpan.Slice(0, index));
                    Advance(index);

                    var ch = unreadSpan[index];
                    if (TomlCodes.IsLf(ch) || (TomlCodes.IsCr(ch) && TryPeek(1, out var lf) && TomlCodes.IsLf(lf)))
                    {
                        break;
                    }
                    ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                }

                bufferWriter.Write(unreadSpan);
                Advance(unreadSpan.Length);
            }

            if (!Utf8.IsValid(bufferWriter.WrittenSpan))
            {
                ExceptionHelper.ThrowInvalidCodePoints();
            }

            return TomlStringHelper.Parse<TomlUnquotedString>(bufferWriter.WrittenSpan);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void SkipCommentSlow()
    {
        Span<byte> pending = stackalloc byte[4];
        var pendingLength = 0;
        var valid = true;

        while (Peek())
        {
            var unreadSpan = sequenceReader.UnreadSpan;
            var index = unreadSpan.IndexOfAny(TomlCodes.ControlChars);
            if ((uint)index < (uint)unreadSpan.Length)
            {
                // Instead of copying the buffer, check it sequentially.
                valid = valid && Utf8Helper.IsValidSegment(unreadSpan.Slice(0, index), pending, ref pendingLength);
                Advance(index);

                var ch = unreadSpan[index];
                if (TomlCodes.IsLf(ch) || (TomlCodes.IsCr(ch) && TryPeek(1, out var lf) && TomlCodes.IsLf(lf)))
                {
                    break;
                }
                ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
            }

            valid = valid && Utf8Helper.IsValidSegment(unreadSpan, pending, ref pendingLength);
            Advance(unreadSpan.Length);
        }

        if (!valid || pendingLength > 0)
        {
            ExceptionHelper.ThrowInvalidCodePoints();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ReadKeyResult ReadKey(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        if (spec.AllowUnicodeInBareKeys)
        {
            return ReadKeyToAllowUnicode(first, mirrorTable, out key);
        }
        else
        {
            return ReadKeyToDisallowUnicode(first, mirrorTable, out key);
        }
    }

    internal ReadKeyResult ReadKeyToAllowUnicode(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        key = default;

        SkipWhiteSpace();

        if (TryPeek(out var ch))
        {
            if (TomlCodes.IsDoubleQuoted(ch))
            {
                var basicKey = ReadBasicKey(mirrorTable, out var basicHashCode);
                key = new TomlHashedKey(basicKey, basicHashCode);
            }
            else if (TomlCodes.IsSingleQuoted(ch))
            {
                var literalKey = ReadLiteralKey(mirrorTable, out var literalHashCode);
                key = new TomlHashedKey(literalKey, literalHashCode);
            }
            else
            {
                switch (ch)
                {
                    case TomlCodes.Symbol.EQUAL:
                        ExceptionHelper.ThrowBareKeyIsEmpty();
                        break;
                    case TomlCodes.Symbol.DOT:
                        if (first)
                        {
                            ExceptionHelper.ThrowTheDotIsDefinedFirst();
                        }
                        ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                        break;
                }

                var unquotedKey = ReadUnquotedStringToAllowUnicode(false, out var hashCode);
                key = new TomlHashedKey(unquotedKey, hashCode);
            }

            SkipWhiteSpace();

            if (TryPeek(out var next))
            {
                switch (next)
                {
                    case TomlCodes.Symbol.EQUAL:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundEqual;
                    case TomlCodes.Symbol.DOT:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundDot;
                    default:
                        ExceptionHelper.ThrowKeyContainsInvalid(next);
                        break;
                }
            }
            else
            {
                ExceptionHelper.ThrowEndOfFileReached();
            }
        }
        else
        {
            ExceptionHelper.ThrowEndOfFileReached();
        }

        return ReadKeyResult.Failed;
    }

    internal ReadKeyResult ReadKeyToDisallowUnicode(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        key = default;

        SkipWhiteSpace();

        if (TryPeek(out var ch))
        {
            // The first character of a bare key must be a letter, digit, or underscore (A-Za-z0-9_-).
            if (TomlCodes.IsBareKey(ch))
            {
                var unquotedKey = ReadUnquotedString<NotTableHeaderMarker>(mirrorTable, out var hashCode);
                key = new TomlHashedKey(unquotedKey, hashCode);
            }
            else if (TomlCodes.IsDoubleQuoted(ch))
            {
                var basicKey = ReadBasicKey(mirrorTable, out var basicHashCode);
                key = new TomlHashedKey(basicKey, basicHashCode);
            }
            else if (TomlCodes.IsSingleQuoted(ch))
            {
                var literalKey = ReadLiteralKey(mirrorTable, out var literalHashCode);
                key = new TomlHashedKey(literalKey, literalHashCode);
            }
            else
            {
                ThrowIfNextByteIsInvalid(first, ch);
                return ReadKeyResult.Failed;
            }

            SkipWhiteSpace();

            if (TryPeek(out var next))
            {
                switch (next)
                {
                    case TomlCodes.Symbol.EQUAL:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundEqual;
                    case TomlCodes.Symbol.DOT:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundDot;
                    default:
                        ExceptionHelper.ThrowKeyContainsInvalid(next);
                        break;
                }
            }
            else
            {
                ExceptionHelper.ThrowEndOfFileReached();
            }
        }
        else
        {
            ExceptionHelper.ThrowEndOfFileReached();
        }

        return ReadKeyResult.Failed;

        [MethodImpl(MethodImplOptions.NoInlining)]
        void ThrowIfNextByteIsInvalid(bool first, byte ch)
        {
            switch (ch)
            {
                case TomlCodes.Symbol.EQUAL:
                    ExceptionHelper.ThrowBareKeyIsEmpty();
                    break;
                case TomlCodes.Symbol.DOT:
                    if (first)
                    {
                        ExceptionHelper.ThrowTheDotIsDefinedFirst();
                    }
                    ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                    break;
                default:
                    ExceptionHelper.ThrowKeyContainsInvalid(ch);
                    break;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ReadKeyResult ReadTableHeaderKey(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        if (spec.AllowUnicodeInBareKeys)
        {
            return ReadTableHeaderKeyToAllowUnicode(first, mirrorTable, out key);
        }
        else
        {
            return ReadTableHeaderKeyToDisallowUnicode(first, mirrorTable, out key);
        }
    }

    internal ReadKeyResult ReadTableHeaderKeyToAllowUnicode(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        key = default;

        SkipWhiteSpace();

        if (TryPeek(out var ch))
        {
            if (TomlCodes.IsDoubleQuoted(ch))
            {
                var basicKey = ReadBasicKey(mirrorTable, out var basicHashCode);
                key = new TomlHashedKey(basicKey, basicHashCode);
            }
            else if (TomlCodes.IsSingleQuoted(ch))
            {
                var literalKey = ReadLiteralKey(mirrorTable, out var literalHashCode);
                key = new TomlHashedKey(literalKey, literalHashCode);
            }
            else
            {
                switch (ch)
                {
                    case TomlCodes.Symbol.DOT:
                        if (first)
                        {
                            ExceptionHelper.ThrowTheDotIsDefinedFirst();
                        }
                        ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                        break;
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        ExceptionHelper.ThrowBareKeyIsEmpty();
                        break;
                }

                var unquotedKey = ReadUnquotedStringToAllowUnicode(true, out var hashCode);
                key = new TomlHashedKey(unquotedKey, hashCode);
            }

            SkipWhiteSpace();

            if (TryPeek(out var next))
            {
                switch (next)
                {
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundEqual;
                    case TomlCodes.Symbol.DOT:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundDot;
                    default:
                        ExceptionHelper.ThrowKeyContainsInvalid(next);
                        break;
                }
            }
            else
            {
                ExceptionHelper.ThrowEndOfFileReached();
            }
        }
        else
        {
            ExceptionHelper.ThrowEndOfFileReached();
        }

        return ReadKeyResult.Failed;
    }

    internal ReadKeyResult ReadTableHeaderKeyToDisallowUnicode(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        key = default;

        SkipWhiteSpace();

        if (TryPeek(out var ch))
        {
            // The first character of a bare key must be a letter, digit, or underscore (A-Za-z0-9_-).
            if (TomlCodes.IsBareKey(ch))
            {
                var unquotedKey = ReadUnquotedString<TableHeaderMarker>(mirrorTable, out var hashCode);
                key = new TomlHashedKey(unquotedKey, hashCode);
            }
            else if (TomlCodes.IsDoubleQuoted(ch))
            {
                var basicKey = ReadBasicKey(mirrorTable, out var basicHashCode);
                key = new TomlHashedKey(basicKey, basicHashCode);
            }
            else if (TomlCodes.IsSingleQuoted(ch))
            {
                var literalKey = ReadLiteralKey(mirrorTable, out var literalHashCode);
                key = new TomlHashedKey(literalKey, literalHashCode);
            }
            else
            {
                ThrowIfNextByteIsInvalid(first, ch);
                return ReadKeyResult.Failed;
            }

            SkipWhiteSpace();

            if (TryPeek(out var next))
            {
                switch (next)
                {
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundEqual;
                    case TomlCodes.Symbol.DOT:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundDot;
                    default:
                        ExceptionHelper.ThrowKeyContainsInvalid(next);
                        break;
                }
            }
            else
            {
                ExceptionHelper.ThrowEndOfFileReached();
            }
        }
        else
        {
            ExceptionHelper.ThrowEndOfFileReached();
        }

        return ReadKeyResult.Failed;

        [MethodImpl(MethodImplOptions.NoInlining)]
        void ThrowIfNextByteIsInvalid(bool first, byte ch)
        {
            switch (ch)
            {
                case TomlCodes.Symbol.DOT:
                    if (first)
                    {
                        ExceptionHelper.ThrowTheDotIsDefinedFirst();
                    }
                    ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                    break;
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                    ExceptionHelper.ThrowBareKeyIsEmpty();
                    break;
            }

            ExceptionHelper.ThrowTableHeaderContainsInvalid(ch);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ReadKeyResult ReadArrayOfTableHeaderKey(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        if (spec.AllowUnicodeInBareKeys)
        {
            return ReadArrayOfTableHeaderKeyToAllowUnicode(first, mirrorTable, out key);
        }
        else
        {
            return ReadArrayOfTableKeyToDisallowUnicode(first, mirrorTable, out key);
        }
    }

    internal ReadKeyResult ReadArrayOfTableHeaderKeyToAllowUnicode(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        key = default;

        SkipWhiteSpace();

        if (TryPeek(out var ch))
        {
            if (TomlCodes.IsDoubleQuoted(ch))
            {
                var basicKey = ReadBasicKey(mirrorTable, out var basicHashCode);
                key = new TomlHashedKey(basicKey, basicHashCode);
            }
            else if (TomlCodes.IsSingleQuoted(ch))
            {
                var literalKey = ReadLiteralKey(mirrorTable, out var literalHashCode);
                key = new TomlHashedKey(literalKey, literalHashCode);
            }
            else
            {
                switch (ch)
                {
                    case TomlCodes.Symbol.DOT:
                        if (first)
                        {
                            ExceptionHelper.ThrowTheDotIsDefinedFirst();
                        }
                        ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                        break;
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        ExceptionHelper.ThrowBareKeyIsEmpty();
                        break;
                }

                var unquotedKey = ReadUnquotedStringToAllowUnicode(true, out var hashCode);
                key = new TomlHashedKey(unquotedKey, hashCode);
            }

            SkipWhiteSpace();

            if (TryPeek(out var next))
            {
                switch (next)
                {
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        Advance(1);
                        if (TryPeek(out var tableHeaderArrayEndCh) && TomlCodes.IsRightSquareBrackets(tableHeaderArrayEndCh))
                        {
                            Advance(1);
                            SkipWhiteSpace();
                            return ReadKeyResult.FoundEqual;
                        }
                        else
                        {
                            ExceptionHelper.ThrowEndOfFileReached();
                            return ReadKeyResult.Failed;
                        }
                    case TomlCodes.Symbol.DOT:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundDot;
                    default:
                        ExceptionHelper.ThrowArrayOfTablesHeaderContainsInvalid(next);
                        break;
                }
            }
            else
            {
                ExceptionHelper.ThrowEndOfFileReached();
            }
        }
        else
        {
            ExceptionHelper.ThrowEndOfFileReached();
        }

        return ReadKeyResult.Failed;
    }

    internal ReadKeyResult ReadArrayOfTableKeyToDisallowUnicode(bool first, TomlTable? mirrorTable, out TomlHashedKey key)
    {
        key = default;

        SkipWhiteSpace();

        if (TryPeek(out var ch))
        {
            // The first character of a bare key must be a letter, digit, or underscore (A-Za-z0-9_-).
            if (TomlCodes.IsBareKey(ch))
            {
                var unquotedKey = ReadUnquotedString<TableHeaderMarker>(mirrorTable, out var hashCode);
                key = new TomlHashedKey(unquotedKey, hashCode);
            }
            else if (TomlCodes.IsDoubleQuoted(ch))
            {
                var basicKey = ReadBasicKey(mirrorTable, out var basicHashCode);
                key = new TomlHashedKey(basicKey, basicHashCode);
            }
            else if (TomlCodes.IsSingleQuoted(ch))
            {
                var literalKey = ReadLiteralKey(mirrorTable, out var literalHashCode);
                key = new TomlHashedKey(literalKey, literalHashCode);
            }
            else
            {
                ThrowIfNextByteIsInvalid(first, ch);
                return ReadKeyResult.Failed;
            }

            SkipWhiteSpace();

            if (TryPeek(out var next))
            {
                switch (next)
                {
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        Advance(1);
                        if (TryPeek(out var tableHeaderArrayEndCh) && TomlCodes.IsRightSquareBrackets(tableHeaderArrayEndCh))
                        {
                            Advance(1);
                            SkipWhiteSpace();
                            return ReadKeyResult.FoundEqual;
                        }
                        else
                        {
                            ExceptionHelper.ThrowEndOfFileReached();
                            return ReadKeyResult.Failed;
                        }
                    case TomlCodes.Symbol.DOT:
                        Advance(1);
                        SkipWhiteSpace();
                        return ReadKeyResult.FoundDot;
                    default:
                        ExceptionHelper.ThrowArrayOfTablesHeaderContainsInvalid(next);
                        break;
                }
            }
            else
            {
                ExceptionHelper.ThrowEndOfFileReached();
            }
        }
        else
        {
            ExceptionHelper.ThrowEndOfFileReached();
        }

        return ReadKeyResult.Failed;

        [MethodImpl(MethodImplOptions.NoInlining)]
        void ThrowIfNextByteIsInvalid(bool first, byte ch)
        {
            switch (ch)
            {
                case TomlCodes.Symbol.DOT:
                    if (first)
                    {
                        ExceptionHelper.ThrowTheDotIsDefinedFirst();
                    }
                    ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                    break;
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                    ExceptionHelper.ThrowBareKeyIsEmpty();
                    break;
            }

            ExceptionHelper.ThrowArrayOfTablesHeaderContainsInvalid(ch);
        }
    }

    public TomlValue ReadValue(int depth)
    {
        if (!TryPeek(out var ch)) ExceptionHelper.ThrowEndOfFileReached();  // value is nothing

        switch (ch)
        {
            case TomlCodes.Symbol.DOUBLEQUOTED:
                return ReadDoubleQuoteString();
            case TomlCodes.Symbol.SINGLEQUOTED:
                return ReadSingleQuoteString();
            case TomlCodes.Symbol.PLUS:
            case TomlCodes.Symbol.MINUS:
                return ReadNumericValueIfLeadingSign();
            case TomlCodes.Number.Zero:
                return ReadNumericValueOrDateIfLeadingZero();
            case TomlCodes.Number.One:
            case TomlCodes.Number.Two:
            case TomlCodes.Number.Three:
            case TomlCodes.Number.Four:
            case TomlCodes.Number.Five:
            case TomlCodes.Number.Six:
            case TomlCodes.Number.Seven:
            case TomlCodes.Number.Eight:
            case TomlCodes.Number.Nine:
                return ReadNumericValueOrDate();
            case TomlCodes.Symbol.LEFTSQUAREBRACKET:
                return ReadArray(depth);
            case TomlCodes.Alphabet.f:
                return ReadBool<FalseMarker>();
            case TomlCodes.Alphabet.t:
                return ReadBool<TrueMarker>();
            case TomlCodes.Alphabet.i:
                return ReadDoubleInf(false);
            case TomlCodes.Alphabet.n:
                return ReadDoubleNan(false);
            case TomlCodes.Symbol.LEFTBRACES:
                return ReadInlineTable(depth);
        }

        ExceptionHelper.ThrowUnexpectedValueFound();
        return default!;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SkipWhiteSpace()
    {
        if (!TryPeek(out var ch))
            return;

        if (!TomlCodes.IsTabOrWhiteSpace(ch))
            return;

        SkipWhiteSpaceSlow();
    }

    private void SkipWhiteSpaceSlow()
    {
        var unreadSpan = sequenceReader.UnreadSpan;
        while (Peek())
        {
            for (var index = 0; index < unreadSpan.Length; index++)
            {
                if (!TomlCodes.IsTabOrWhiteSpace(unreadSpan[index]))
                {
                    Advance(index);
                    return;
                }
            }
            Advance(unreadSpan.Length);
            unreadSpan = sequenceReader.CurrentSpan;
        }
    }

    public void SkipOneLine()
    {
        while (TryPeek(out var ch))
        {
            if (TrySkipIfNewLine<NotThrowControlCharacterMarker>(ch))
                break;
            Advance(1);
        }
    }

    public void SkipWhiteSpaceAndNewLine()
    {
        while (TryPeek(out var ch))
        {
            switch (ch)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                    Advance(1);
                    continue;
                case TomlCodes.Symbol.LINEFEED:
                    Advance(1);
                    IncreaseLineNumber();
                    continue;
                case TomlCodes.Symbol.CARRIAGE:
                    if (TryPeek(1, out var linebreakCh) && TomlCodes.IsLf(linebreakCh))
                    {
                        Advance(2);
                        IncreaseLineNumber();
                        continue;
                    }
                    return;
                default:
                    return;
            }
        }
    }

    private void SkipWhiteSpaceAndCommentAndNewLine()
    {
        SkipWhiteSpaceAndNewLine();
        while (TryPeek(out var ch) && ch == TomlCodes.Symbol.NUMBERSIGN)
        {
            SkipComment();
            SkipWhiteSpaceAndNewLine();
        }
    }

    public bool TrySkipIfNewLine<TThrowControlCharacterMarker>(byte ch)
        where TThrowControlCharacterMarker : struct
    {
        if (TomlCodes.IsLf(ch))
        {
            Advance(1);
            IncreaseLineNumber();
            return true;
        }
        else if (TomlCodes.IsCr(ch))
        {
            if (TryPeek(1, out var linebreakCh) && TomlCodes.IsLf(linebreakCh))
            {
                Advance(2);
                IncreaseLineNumber();
                return true;
            }
            if (TomlCodes.IsEscape(linebreakCh))
            {
                if (typeof(TThrowControlCharacterMarker) == typeof(ThrowControlCharacterMarker))
                {
                    ExceptionHelper.ThrowEscapeCharactersIncluded(linebreakCh);
                }
                return false;
            }
        }

        if (TomlCodes.IsEscape(ch))
        {
            if (typeof(TThrowControlCharacterMarker) == typeof(ThrowControlCharacterMarker))
            {
                ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
            }
        }

        return false;
    }

    [DebuggerStepThrough]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void IncreaseLineNumber()
    {
        if (Peek()) LineNumber++;
    }

    [DebuggerStepThrough]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Advance(long length)
        => sequenceReader.Advance(length);

    [DebuggerStepThrough]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Rewind(long length)
        => sequenceReader.Rewind(length);

    [DebuggerStepThrough]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryPeek(out byte ch)
        => sequenceReader.TryPeek(out ch);

    [DebuggerStepThrough]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryPeek(long offset, out byte value)
        => sequenceReader.TryPeek(offset, out value);

    [DebuggerStepThrough]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool Peek()
        => !sequenceReader.End;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ReadEqual()
    {
        if (!Peek())
            ExceptionHelper.ThrowEndOfFileReachedAfterKey();

        Advance(1); // skip "="
    }

    internal TomlString ReadDoubleQuoteString()
    {
        var doubleQuoteCount = 1;
        var index = 1;
        while (TryPeek(index++, out var ch))
        {
            if (TomlCodes.IsDoubleQuoted(ch))
            {
                doubleQuoteCount++;
            }
            else
            {
                goto BREAK;
            }
        }

    BREAK:
        switch (doubleQuoteCount)
        {
            case 1:
            case 2:
                return ReadDoubleQuoteSingleLineString<TomlBasicString, TomlBasicString>(null);
            case 3:
            case 4:
            case 5:
                return ReadDoubleQuoteMultiLineString();
            case 6: // first(3) + end(3) = 6 
                Advance(6);
                return TomlMultiLineBasicString.EmptyString;
            case 7: // first(3) + one adjacent mark(1) + end(3) = 7
                Advance(7);
                return new TomlMultiLineBasicString("\"");
            case 8: // first(3) + two adjacent mark(2) + end(3) = 8
                Advance(8);
                return new TomlMultiLineBasicString("\"\"");
        }

        return ExceptionHelper.NotReturnThrow<TomlString>(ExceptionHelper.ThrowThreeOrMoreQuotationMarks);
    }

    internal T ReadDoubleQuoteSingleLineString<T, TParser>(TomlTable? mirrorTable)
        where TParser : ITomlStringParser<T>
    {
        Advance(1); // "

        // Vectorized scan for the next control character / '"' / '\'.
        // In the dominant case (closing quote in the current span, no escape sequence)
        // the value is parsed directly from the slice without renting a buffer writer.
        var unreadSpan = sequenceReader.UnreadSpan;
        var index = unreadSpan.IndexOfAny(TomlCodes.BasicStringStopChars);
        if (index >= 0)
        {
            var ch = unreadSpan.At(index);
            if (TomlCodes.IsDoubleQuoted(ch))
            {
                var value = unreadSpan[..index];
                if (!Utf8.IsValid(value))
                    ExceptionHelper.ThrowInvalidCodePoints();

                Advance(index + 1);

                return TParser.Parse(value, mirrorTable);
                //return T.Parse(value);
            }
            if (!TomlCodes.IsBackSlash(ch))
            {
                ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
            }
        }

        return ReadDoubleQuoteSingleLineStringSlow<T, TParser>(index, mirrorTable);
    }

    private T ReadDoubleQuoteSingleLineStringSlow<T, TParser>(int index, TomlTable? mirrorTable)
        where TParser : ITomlStringParser<T>
    {
        // Escape sequence or segment boundary
        // accumulate into a buffer writer, bulk-copying each clean run up to the next stop byte.
        // index carries the scan result already computed for the current span by the fast path.

        var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
        try
        {
            var unreadSpan = sequenceReader.UnreadSpan;
            var closingQuotationMarks = false;

            while (this.Peek())
            {
                if (index < 0)
                {
                    bufferWriter.Write(unreadSpan);
                    Advance(unreadSpan.Length);
                    unreadSpan = sequenceReader.CurrentSpan;

                    // Scan for the next control character.
                    index = unreadSpan.IndexOfAny(TomlCodes.BasicStringStopChars);
                    continue;
                }

                var ch = unreadSpan.At(index);
                if (TomlCodes.IsDoubleQuoted(ch))
                {
                    bufferWriter.Write(unreadSpan[..index]);
                    Advance(index + 1);
                    closingQuotationMarks = true;
                    break;
                }
                if (!TomlCodes.IsBackSlash(ch))
                {
                    ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                }
                bufferWriter.Write(unreadSpan[..index]);
                Advance(index);
                ParseEscapeSequence(bufferWriter, multiLine: false);
                unreadSpan = sequenceReader.UnreadSpan;

                // Scan for the next control character.
                index = unreadSpan.IndexOfAny(TomlCodes.BasicStringStopChars);
            }

            if (!closingQuotationMarks)
                ExceptionHelper.ThrowBasicStringsIsNotClosedWithClosingQuotationMarks();

            if (!Utf8.IsValid(bufferWriter.WrittenSpan))
                ExceptionHelper.ThrowInvalidCodePoints();

            return TParser.Parse(bufferWriter.WrittenSpan, mirrorTable);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
        }
    }

    private TomlString ReadDoubleQuoteMultiLineString()
    {
        Advance(3); // """

        if (TryPeek(out var newlineCh) && TomlCodes.IsNewLine(newlineCh))
        {
            if (TomlCodes.IsCr(newlineCh))
            {
                if (TryPeek(1, out var linebreakCh) && TomlCodes.IsLf(linebreakCh))
                {
                    Advance(2);
                    IncreaseLineNumber();
                }
            }
            else if (TomlCodes.IsLf(newlineCh))
            {
                Advance(1);
                IncreaseLineNumber();
            }
        }

        var closingThreeQuotationMarks = false;
        var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();

        while (TryPeek(out var ch))
        {
            if (TomlCodes.IsEscape(ch))
            {
                if (TomlCodes.IsLf(ch))
                {
                    Advance(1);
                    bufferWriter.Write(ch);
                    IncreaseLineNumber();
                    continue;
                }
                else if (TomlCodes.IsCr(ch))
                {
                    if (TryPeek(1, out var lf) && TomlCodes.IsLf(lf))
                    {
                        Advance(2);
                        bufferWriter.Write(ch);
                        bufferWriter.Write(lf);
                        IncreaseLineNumber();
                        continue;
                    }
                }
                ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
            }
            else if (TomlCodes.IsDoubleQuoted(ch))
            {
                var doubleQuotedCount = 1;
                Advance(1);
                while (TryPeek(out var ch2) && TomlCodes.IsDoubleQuoted(ch2))
                {
                    Advance(1);
                    doubleQuotedCount++;
                    if (doubleQuotedCount == 3)
                    {
                        while (TryPeek(out var ch3))
                        {
                            if (TomlCodes.IsDoubleQuoted(ch3))
                            {
                                if (++doubleQuotedCount >= 6)
                                    ExceptionHelper.ThrowConsecutiveQuotationMarksOf3();
                                Advance(1);
                                bufferWriter.Write(TomlCodes.Symbol.DOUBLEQUOTED);
                                continue;
                            }
                            closingThreeQuotationMarks = true;
                            goto BREAK;
                        }
                        closingThreeQuotationMarks = true;
                        goto BREAK;
                    }
                }
                for (int i = 0; i < doubleQuotedCount; i++)
                {
                    bufferWriter.Write(TomlCodes.Symbol.DOUBLEQUOTED);
                }
                continue;
            }
            else if (TomlCodes.IsBackSlash(ch))
            {
                ParseEscapeSequence(bufferWriter, multiLine: true);
                continue;
            }

            bufferWriter.Write(ch);
            Advance(1);
        }
    BREAK:

        if (!closingThreeQuotationMarks)
            ExceptionHelper.ThrowMultilineBasicStringsIsNotClosedWithClosingThreeQuotationMarks();

        try
        {
            if (!Utf8.IsValid(bufferWriter.WrittenSpan))
                ExceptionHelper.ThrowInvalidCodePoints();

            return TomlStringHelper.Parse<TomlMultiLineBasicString>(bufferWriter.WrittenSpan);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
        }

    }

    private void ParseEscapeSequence(ArrayPoolBufferWriter<byte> bufferWriter, bool multiLine)
    {
        Advance(1); // /

        var result = TomlCodes.TryParseEscapeSequence(
            ref sequenceReader,
            bufferWriter,
            multiLine: multiLine,
            supportsEscapeSequenceE: spec.SupportsEscapeSequenceE,
            supportsEscapeSequenceX: spec.SupportsEscapeSequenceX,
            throwError: true);
        switch (result)
        {
            case EscapeSequenceResult.Success:
                return;
            case EscapeSequenceResult.Failure:
                ExceptionHelper.ThrowInvalidEscapeSequence();
                return;
            case EscapeSequenceResult.Unescaped:
                SkipWhiteSpace();
                if (TryPeek(out var ch) && !TomlCodes.IsNewLine(ch))
                {
                    ExceptionHelper.ThrowInvalidEscapeSequence();
                }
                SkipWhiteSpaceAndNewLine();
                return;
            default:
                ExceptionHelper.ThrowInvalidEscapeSequence();
                return;
        }
    }

    internal TomlString ReadSingleQuoteString()
    {
        var singleQuoteCount = 1;
        var index = 1;
        while (TryPeek(index++, out var ch))
        {
            if (TomlCodes.IsSingleQuoted(ch))
            {
                singleQuoteCount++;
            }
            else
            {
                goto BREAK;
            }
        }

    BREAK:
        switch (singleQuoteCount)
        {
            case 1:
            case 2:
                return ReadSingleQuoteSingleLineString<TomlLiteralString, TomlLiteralString>(null);
            case 3:
            case 4:
            case 5:
                return ReadSingleQuoteMultiLineString();
            case 6: // first(3) + end(3) = 6 
                Advance(6);
                return TomlMultiLineLiteralString.EmptyString;
            case 7: // first(3) + one adjacent mark(1) + end(3) = 7
                Advance(7);
                return new TomlMultiLineLiteralString("'");
            case 8: // first(3) + two adjacent mark(2) + end(3) = 8
                Advance(8);
                return new TomlMultiLineLiteralString("''");
        }

        return ExceptionHelper.NotReturnThrow<TomlString>(ExceptionHelper.ThrowConsecutiveSingleQuotationMarksOf3);
    }

    internal T ReadSingleQuoteSingleLineString<T, TParser>(TomlTable? mirrorTable)
        where TParser : ITomlStringParser<T>
    {
        Advance(1); // '

        var unreadSpan = sequenceReader.UnreadSpan;
        var closingQuotationMarks = false;
        var fullSpan = true;
        var totalLength = 0;

        ArrayPoolBufferWriter<byte>? bufferWriter = default;
        while (this.Peek())
        {
            for (var index = 0; index < unreadSpan.Length; index++)
            {
                var ch = unreadSpan[index];
                if (TomlCodes.IsEscape(ch))
                {
                    ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                }
                else if (TomlCodes.IsSingleQuoted(ch))
                {
                    if (!fullSpan)
                        bufferWriter!.Write(unreadSpan.Slice(0, index));

                    Advance(index + 1);
                    closingQuotationMarks = true;
                    goto BREAK;
                }
                totalLength++;
            }
            bufferWriter ??= RecycleArrayPoolBufferWriter<byte>.Rent();
            bufferWriter.Write(unreadSpan);
            Advance(unreadSpan.Length);
            unreadSpan = sequenceReader.CurrentSpan;
            fullSpan = false;
            continue;
        }

    BREAK:
        if (!closingQuotationMarks)
            ExceptionHelper.ThrowLiteralStringsIsNotClosedWithClosingQuoted();

        if (fullSpan)
        {
            // A key is stored as raw bytes and never decoded, so it has to be validated here.
            var value = unreadSpan[..totalLength];
            if (!Utf8.IsValid(value))
                ExceptionHelper.ThrowInvalidCodePoints();

            return TParser.Parse(value, mirrorTable);
        }

        try
        {
            if (!Utf8.IsValid(bufferWriter!.WrittenSpan))
                ExceptionHelper.ThrowInvalidCodePoints();

            return TParser.Parse(bufferWriter!.WrittenSpan, mirrorTable);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter!);
        }
    }

    private TomlString ReadSingleQuoteMultiLineString()
    {
        Advance(3); // '''

        if (TryPeek(out var newlineCh))
        {
            if (TomlCodes.IsCr(newlineCh))
            {
                if (TryPeek(1, out var linebreakCh) && TomlCodes.IsLf(linebreakCh))
                {
                    IncreaseLineNumber();
                    Advance(2);
                }
            }
            else if (TomlCodes.IsLf(newlineCh))
            {
                IncreaseLineNumber();
                Advance(1);
            }
        }

        var unreadSpan = sequenceReader.UnreadSpan;
        var fullSpan = true;
        var totalLength = 0;
        var singleQuotedContinuousCount = 0;

        ArrayPoolBufferWriter<byte>? bufferWriter = default;
        while (this.Peek())
        {
            for (var index = 0; index < unreadSpan.Length; index++)
            {
                var ch = unreadSpan[index];
                if (TomlCodes.IsEscape(ch))
                {
                    switch (ch)
                    {
                        case TomlCodes.Symbol.LINEFEED:
                            singleQuotedContinuousCount = 0;
                            totalLength++;
                            IncreaseLineNumber();
                            continue;
                        case TomlCodes.Symbol.CARRIAGE:
                            if (TryPeek(index + 1, out var lf) && TomlCodes.IsLf(lf))
                            {
                                singleQuotedContinuousCount = 0;
                                totalLength += 2;
                                if (++index >= unreadSpan.Length)
                                {
                                    continue;
                                }
                                IncreaseLineNumber();
                                continue;
                            }
                            ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                            return default;
                        case TomlCodes.Symbol.TAB:
                            singleQuotedContinuousCount = 0;
                            totalLength++;
                            continue;
                        default:
                            ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                            return default;
                    }
                }
                else if (TomlCodes.IsSingleQuoted(ch))
                {
                    singleQuotedContinuousCount++;
                    if (singleQuotedContinuousCount == 3)
                    {
                        if (!fullSpan)
                            bufferWriter!.Write(unreadSpan.Slice(0, index));
                        Advance(index + 1);
                        goto BREAK;
                    }
                    totalLength++;
                }
                else
                {
                    singleQuotedContinuousCount = 0;
                    totalLength++;
                }
            }
            bufferWriter ??= RecycleArrayPoolBufferWriter<byte>.Rent();
            bufferWriter.Write(unreadSpan);
            Advance(unreadSpan.Length);
            unreadSpan = sequenceReader.CurrentSpan;
            fullSpan = false;
            continue;
        }
    BREAK:
        // not closed
        if (singleQuotedContinuousCount < 3)
        {
            ExceptionHelper.ThrowTheEndIsNotClosedInThreeSingleQuotationMarks();
            return default!;
        }

        var singleQuotedContinuousCountAtTheEnd = 0;
        if (TryPeek(out var quoteCh) && TomlCodes.IsSingleQuoted(quoteCh))
        {
            singleQuotedContinuousCountAtTheEnd++;
            bufferWriter?.Write(quoteCh);
            if (TryPeek(1, out quoteCh) && TomlCodes.IsSingleQuoted(quoteCh))
            {
                singleQuotedContinuousCountAtTheEnd++;
                bufferWriter?.Write(quoteCh);
                if (TryPeek(2, out quoteCh) && TomlCodes.IsSingleQuoted(quoteCh))
                {
                    if (bufferWriter != null)
                        RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter!);
                    ExceptionHelper.ThrowConsecutiveSingleQuotationMarksOf3();
                }
            }
            Advance(singleQuotedContinuousCountAtTheEnd);
        }

        if (fullSpan)
        {
            return TomlStringHelper.Parse<TomlMultiLineLiteralString>(unreadSpan.Slice(0, totalLength + singleQuotedContinuousCountAtTheEnd - 2));
        }

        try
        {
            var written = bufferWriter!.WrittenSpan;
            var written2 = written.Slice(0, written.Length - 2);
            if (!Utf8.IsValid(written2))
                ExceptionHelper.ThrowInvalidCodePoints();

            return TomlStringHelper.Parse<TomlMultiLineLiteralString>(written2);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter!);
        }
    }

    private TomlDottedKey ReadBasicKey(TomlTable? mirrorTable, out int hashCode)
    {
        Advance(1);

        var unreadSpan = sequenceReader.UnreadSpan;
        var index = unreadSpan.IndexOfAny(TomlCodes.BasicStringStopChars);
        if (index >= 0)
        {
            var ch = unreadSpan.At(index);
            if (TomlCodes.IsDoubleQuoted(ch))
            {
                var value = unreadSpan[..index];
                if (!Utf8.IsValid(value))
                    ExceptionHelper.ThrowInvalidCodePoints();

                Advance(index + 1);

                return mirrorTable.GetKey(value, TomlStringType.Basic, out hashCode);
            }
            if (!TomlCodes.IsBackSlash(ch))
            {
                ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
            }
        }

        var key = ReadDoubleQuoteSingleLineStringSlow<TomlDottedKey, BasicKeyParser>(index, mirrorTable);
        hashCode = ByteArrayHash.ToInt32(key.ValueSpan);
        return key;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlDottedKey ReadLiteralKey(TomlTable? mirrorTable, out int hashCode)
    {
        var key = ReadSingleQuoteSingleLineString<TomlDottedKey, LiteralKeyParser>(mirrorTable);
        hashCode = ByteArrayHash.ToInt32(key.ValueSpan);
        return key;
    }

    internal TomlDottedKey ReadUnquotedString<TMarker>(TomlTable? mirrorTable, out int hashCode)
        where TMarker : struct
    {
        var unreadSpan = sequenceReader.UnreadSpan;
        var fullSpan = true;
        var totalLength = 0;
        ArrayPoolBufferWriter<byte>? bufferWriter = null;

        while (this.Peek())
        {
            // Vectorized scan
            // TAB/SPACE/DOT/EQUAL are never bare key characters, so the first non-bare-key byte is either a terminator
            // (or, for ']', a terminator only when parsing a table header) or invalid.
            var index = unreadSpan.IndexOfAnyExcept(TomlCodes.BareKeyChars);
            if (index >= 0)
            {
                // If ch is less than 64 (ulong bit size), we can use a single immediate bitmask to classify it as a terminator or not.
                // TAB(0x09)/SPACE(0x20)/DOT(0x2E)/EQUAL(0x3D) are all < 64 are all, it can be represented using terminatorBitMask.
                // ']' (0x5D) is a terminator only for table headers.
                const ulong terminatorBitMask =
                    (1UL << TomlCodes.Symbol.TAB) | (1UL << TomlCodes.Symbol.SPACE) |
                    (1UL << TomlCodes.Symbol.DOT) | (1UL << TomlCodes.Symbol.EQUAL);

                var ch = unreadSpan.At(index);
                var isTerminator = ch < 64
                    ? ((terminatorBitMask >> ch) & 1) != 0
                    : typeof(TMarker) == typeof(TableHeaderMarker) && ch == TomlCodes.Symbol.RIGHTSQUAREBRACKET;
                if (!isTerminator)
                {
                    ExceptionHelper.ThrowBareKeyContainsInvalid(ch);
                }
                if (!fullSpan)
                {
                    bufferWriter!.Write(unreadSpan.Slice(0, index));
                }
                totalLength = index;
                Advance(index);
                goto BREAK;
            }
            bufferWriter ??= RecycleArrayPoolBufferWriter<byte>.Rent();
            bufferWriter.Write(unreadSpan);
            Advance(unreadSpan.Length);
            unreadSpan = sequenceReader.CurrentSpan;
            fullSpan = false;
        }

    BREAK:
        if (fullSpan)
        {
            return mirrorTable.GetKey(unreadSpan[..totalLength], TomlStringType.Unquoted, out hashCode);
        }
        try
        {
            return mirrorTable.GetKey(bufferWriter!.WrittenSpan, TomlStringType.Unquoted, out hashCode);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter!);
        }
    }

    internal TomlDottedKey ReadUnquotedStringToAllowUnicode(bool isTableHeader, out int hashCode)
    {
        var unreadSpan = sequenceReader.UnreadSpan;
        var fullSpan = true;
        var totalLength = 0;
        ArrayPoolBufferWriter<byte>? bufferWriter = default;

        while (this.Peek())
        {
            for (var index = 0; index < unreadSpan.Length; index++)
            {
                var ch = unreadSpan[index];
                switch (ch)
                {
                    case TomlCodes.Symbol.TAB:
                    case TomlCodes.Symbol.SPACE:
                    case TomlCodes.Symbol.DOT:
                    case TomlCodes.Symbol.EQUAL:
                        if (!fullSpan)
                        {
                            bufferWriter!.Write(unreadSpan.Slice(0, index));
                        }
                        Advance(index);
                        goto BREAK;
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                        if (isTableHeader)
                        {
                            if (!fullSpan)
                            {
                                bufferWriter!.Write(unreadSpan.Slice(0, index));
                            }
                            Advance(index);
                            goto BREAK;
                        }
                        ExceptionHelper.ThrowBareKeyContainsInvalid(ch);
                        break;
                }
                totalLength++;
            }
            bufferWriter ??= RecycleArrayPoolBufferWriter<byte>.Rent();
            bufferWriter.Write(unreadSpan);
            Advance(unreadSpan.Length);
            unreadSpan = sequenceReader.CurrentSpan;
            fullSpan = false;
        }

    BREAK:
        if (fullSpan)
        {
            var keySpan = unreadSpan[..totalLength];
            if (Utf8Helper.ContainInvalidSequencesInUnquotedKey(keySpan))
            {
                ExceptionHelper.ThrowInvalidCodePoints();
            }
            hashCode = ByteArrayHash.ToInt32(keySpan);
            return TomlDottedKey.Create(keySpan, TomlStringType.Unquoted);
        }
        try
        {
            var keySpan = bufferWriter!.WrittenSpan;
            if (Utf8Helper.ContainInvalidSequencesInUnquotedKey(keySpan))
            {
                ExceptionHelper.ThrowInvalidCodePoints();
            }
            hashCode = ByteArrayHash.ToInt32(keySpan);
            return TomlDottedKey.Create(keySpan, TomlStringType.Unquoted);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter!);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly void EnsureCanNest(int depth)
    {
        if (depth >= maxDepth)
            ExceptionHelper.ThrowMaxDepthExceeded(maxDepth);

        if (depth >= StackMaxDepth && !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            ExceptionHelper.ThrowInsufficientExecutionStack();
    }

    internal TomlArray ReadArray(int depth)
    {
        EnsureCanNest(depth);
        depth++;

        Advance(1); // [

        var initialArray = default(InlineArray16<TomlValue>);
        Span<TomlValue> initialArraySpan = initialArray;
        var arrayBuilder = new InlineArrayBuilder<TomlValue>(initialArraySpan);

        var comma = true;
        var commaCount = 0;
        var closingBracket = false;
        while (Peek())
        {
            // Scan the current segment with a local index so a run of delimiters costs a single
            // Advance and the position stays in a register. Peek() == true guarantees a non-empty
            // UnreadSpan (Advance rolls into the next segment when the current one is exhausted).
            var unreadSpan = sequenceReader.UnreadSpan;
            var index = 0;
            while (index < unreadSpan.Length)
            {
                var ch = unreadSpan.At(index);
                if (!IsArraySpecial(ch))
                {
                    Advance(index);
                    if (!comma) ExceptionHelper.ThrowNotSeparatedByCommas();
                    comma = false;
                    arrayBuilder.Add(ReadValue(depth));
                    goto RESCAN;
                }
                if (ch is TomlCodes.Symbol.SPACE or TomlCodes.Symbol.TAB)
                {
                    index++;
                    continue;
                }
                if (ch == TomlCodes.Symbol.COMMA)
                {
                    if (comma)
                    {
                        Advance(index);
                        if (commaCount > 0)
                            ExceptionHelper.ThrowCommasAreUsedMoreThanOnce();
                        else
                            ExceptionHelper.ThrowTheCommaIsDefinedFirst();
                    }
                    comma = true;
                    commaCount++;
                    index++;
                    continue;
                }
                if (ch == TomlCodes.Symbol.RIGHTSQUAREBRACKET)
                {
                    closingBracket = true;
                    Advance(index + 1);
                    goto BREAK;
                }
                if (ch == TomlCodes.Symbol.LINEFEED)
                {
                    index++;
                    if (index < unreadSpan.Length)
                    {
                        LineNumber++; // more bytes follow in this segment, so not EOF
                        continue;
                    }
                    Advance(index);
                    IncreaseLineNumber();
                    goto RESCAN;
                }

                // Rare specials ('[', '#', CR): sync the reader and use the reader-based logic.
                Advance(index);
                if (ch == TomlCodes.Symbol.LEFTSQUAREBRACKET)
                {
                    if (!comma) ExceptionHelper.ThrowNotSeparatedByCommas();
                    comma = false;
                    arrayBuilder.Add(ReadArray(depth));
                    goto RESCAN;
                }
                if (ch == TomlCodes.Symbol.NUMBERSIGN)
                {
                    SkipComment();
                    goto RESCAN;
                }
                // CR
                Advance(1);
                if (TryPeek(out var linebreakCh) && TomlCodes.IsLf(linebreakCh))
                {
                    Advance(1);
                    IncreaseLineNumber();
                    goto RESCAN;
                }
                return ExceptionHelper.NotReturnThrow<TomlArray, byte>(ExceptionHelper.ThrowEscapeCharactersIncluded, ch);
            }
            Advance(unreadSpan.Length);
        RESCAN:
            ;
        }
    BREAK:

        if (!closingBracket)
            ExceptionHelper.ThrowTheArrayIsNotClosedWithClosingBrackets();

        var array = new TomlArray(arrayBuilder.Count);
        if (arrayBuilder.Count > 0)
        {
            var listSpan = array.SetCount(arrayBuilder.Count);
            arrayBuilder.CopyToAndReturn(listSpan);
        }

        return array;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool IsArraySpecial(byte ch)
        {
            // Array-level specials: TAB, LF, CR, SPACE, '#', ',', '[', ']'. Any other byte starts a value.
            // '['=0x5B and ']'=0x5D exceed a single ulong mask, hence two words selected by ch < 64.
            const ulong ArraySpecialBitMask0 = (1UL << TomlCodes.Symbol.TAB) | (1UL << TomlCodes.Symbol.LINEFEED) | (1UL << TomlCodes.Symbol.CARRIAGE) | (1UL << TomlCodes.Symbol.SPACE) | (1UL << TomlCodes.Symbol.NUMBERSIGN) | (1UL << TomlCodes.Symbol.COMMA);
            const ulong ArraySpecialBitMask1 = (1UL << (TomlCodes.Symbol.LEFTSQUAREBRACKET - 64)) | (1UL << (TomlCodes.Symbol.RIGHTSQUAREBRACKET - 64));

            return ch < 128 && (((ch < 64 ? ArraySpecialBitMask0 : ArraySpecialBitMask1) >> ch) & 1) != 0;
        }
    }

    private TomlInlineTable ReadInlineTable(int depth)
    {
        EnsureCanNest(depth);
        depth++;

        Advance(1); // {

        if (spec.AllowNewlinesInInlineTables) // TOML v1.1.0
        {
            SkipWhiteSpaceAndCommentAndNewLine();
        }
        else
        {
            SkipWhiteSpace();
        }

        if (TryPeek(out var c)) // empty inlinetable
        {
            if (TomlCodes.IsRightBraces(c))
            {
                Advance(1); // }
                return TomlInlineTable.Empty;
            }
        }
        else
        {
            ExceptionHelper.ThrowInlineTableIsNotClosedWithClosingCurlyBrackets();
            return default;
        }

        var inlineTable = new TomlInlineTable();
        do
        {
            var table = inlineTable.Table;

            var readResult = ReadKey(true, null, out var key);
            while (readResult == ReadKeyResult.FoundDot)
            {
                table = table.GetOrAddKeyTable(key);
                readResult = ReadKey(false, null, out key);
            }

            table.AddKeyValue(key, ReadValue(depth));

            if (spec.AllowNewlinesInInlineTables) // TOML v1.1.0
            {
                SkipWhiteSpaceAndCommentAndNewLine();
            }
            else
            {
                SkipWhiteSpace();
            }

            if (TryPeek(out var ch))
            {
                if (TomlCodes.IsComma(ch))
                {
                    Advance(1);
                    if (spec.AllowNewlinesInInlineTables) // TOML v1.1.0
                    {
                        SkipWhiteSpaceAndCommentAndNewLine();
                    }
                    else
                    {
                        SkipWhiteSpace();
                    }

                    if (TryPeek(out var ch2))
                    {
                        if (TomlCodes.IsRightBraces(ch2))
                        {
                            if (spec.AllowTrailingCommaInInlineTables) // TOML v1.1.0
                            {
                                Advance(1);
                                return inlineTable;
                            }
                            ExceptionHelper.ThrowTrailingCommaIsNotAllowed();
                        }
                        continue;
                    }
                }
                if (TomlCodes.IsRightBraces(ch))
                {
                    Advance(1);
                    return inlineTable;
                }
                ExceptionHelper.ThrowIncorrectTomlInlineTableFormat();
            }

        } while (Peek());

        ExceptionHelper.ThrowInlineTableIsNotClosedWithClosingCurlyBrackets();
        return default;
    }

    internal TomlBoolean ReadBool<TMarker>()
        where TMarker : struct
    {
        var length = typeof(TMarker) == typeof(TrueMarker) ? 4 : 5;

        TomlBoolean value = default!;
        if (sequenceReader.TryFullSpan(length, out var bytes))
        {
            value = TomlBoolean.Parse(bytes);
        }
        else
        {
            var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
            try
            {
                if (sequenceReader.TryGetbytes(length, bufferWriter))
                {
                    value = TomlBoolean.Parse(bufferWriter.WrittenSpan);
                }
                else
                {
                    ExceptionHelper.ThrowEndOfFileReached();
                }
            }
            finally
            {
                RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
            }
        }

        // Verify that the trailing byte does not contain an invalid byte
        if (TryPeek(out var nextByte))
        {
            switch (nextByte)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.NUMBERSIGN:
                    break;
                default:
                    ExceptionHelper.ThrowIncorrectTomlBooleanFormat();
                    break;
            }
        }

        return value;
    }

    internal TomlValue ReadNumericValueOrDate()
    {
        var span = sequenceReader.UnreadSpan;
        ulong value = 0;
        byte ch = 0;
        var index = 0;
        while ((uint)index < (uint)span.Length)
        {
            ch = span[index];
            var digit = (uint)(ch - TomlCodes.Number.Zero);
            if (digit > 9)
            {
                if (IsNumericValueEnd(ch))
                {
                    goto INTEGER;
                }
                goto NOT_DIGIT;
            }

            value = value * 10 + digit;
            index++;
        }

        if (sequenceReader.Remaining != span.Length) goto SLOW;
        goto INTEGER;

    NOT_DIGIT:
        if (ch == TomlCodes.Symbol.DOT || (ch | 0x20) == TomlCodes.Alphabet.e)
        {
            if (index < 4)
            {
                // If the number of digits is less than 4,
                // we need to check if the remaining bytes are enough to determine if it's a date or time format.
                if (span.Length <= 4 && sequenceReader.Remaining != span.Length) goto SLOW;
                if (IsSimilarDateOrTimeFormat(span)) goto SLOW;
            }
            return ReadDoubleFromSpan(index, false);
        }

        // Check Date or Time format
        if (ch == TomlCodes.Symbol.MINUS && index == 4) return ReadDateOrNumericValue();
        if (ch == TomlCodes.Symbol.COLON && index == 2) return ReadTimeOrNumericValue();
        if (ch == TomlCodes.Symbol.UNDERSCORE) return ReadNumericValueWithUnderscore(value, index);

        if (ch == TomlCodes.Symbol.CARRIAGE)
        {
            var next = index + 1;
            if ((uint)next < (uint)span.Length && TomlCodes.IsLf(span[next])) goto INTEGER;
        }
        goto SLOW;

    INTEGER:
        if (index > 19 || value > long.MaxValue) goto SLOW;
        Advance(index);
        return TomlInteger.Create((long)value);

    SLOW:
        return ReadNumericValueOrDateSlow();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlValue ReadNumericValueWithUnderscore(ulong value, int index)
    {
        var span = sequenceReader.UnreadSpan;
        var digitCount = index;
        byte ch;
        do
        {
            index++;
            if ((uint)index >= (uint)span.Length) goto SLOW;

            var digit = (uint)(span[index] - TomlCodes.Number.Zero);
            if (digit > 9) goto SLOW;

            do
            {
                value = value * 10 + digit;
                digitCount++;
                index++;
                if ((uint)index >= (uint)span.Length)
                {
                    if (sequenceReader.Remaining != span.Length) goto SLOW;
                    goto INTEGER;
                }

                ch = span[index];
                digit = (uint)(ch - TomlCodes.Number.Zero);
            } while (digit <= 9);
        } while (ch == TomlCodes.Symbol.UNDERSCORE);

        if (IsNumericValueEnd(ch)) goto INTEGER;

        if (ch == TomlCodes.Symbol.DOT || (ch | 0x20) == TomlCodes.Alphabet.e)
        {
            if (index < 4 && (span.Length <= 4 || IsSimilarDateOrTimeFormat(span))) goto SLOW;
            return ReadDoubleFromSpan(index, true);
        }

        if (ch == TomlCodes.Symbol.CARRIAGE)
        {
            var next = index + 1;
            if ((uint)next < (uint)span.Length && TomlCodes.IsLf(span[next])) goto INTEGER;
        }
        goto SLOW;

    INTEGER:
        if (digitCount > 19 || value > long.MaxValue) goto SLOW;
        Advance(index);
        return TomlInteger.Create((long)value);

    SLOW:
        return ReadNumericValueOrDateSlow();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlFloat ReadDoubleFromSpan(int index, bool hasUnderscore)
    {
        var span = sequenceReader.UnreadSpan;
        if ((uint)index < (uint)span.Length && span[index] == TomlCodes.Symbol.DOT)
        {
            index = SkipDigits(span, index + 1, ref hasUnderscore);
            if (index < 0)
            {
                return ReadDouble();
            }
        }

        if ((uint)index < (uint)span.Length && (span[index] | 0x20) == TomlCodes.Alphabet.e)
        {
            index++;
            if ((uint)index < (uint)span.Length && TomlCodes.IsPlusOrMinusSign(span[index]))
            {
                index++;
            }
            index = SkipDigits(span, index, ref hasUnderscore);
            if (index < 0)
            {
                return ReadDouble();
            }
        }

        if ((uint)index < (uint)span.Length)
        {
            var ch = span[index];
            if (!IsNumericValueEnd(ch))
            {
                if (ch != TomlCodes.Symbol.CARRIAGE)
                {
                    return ReadDouble();
                }
                var next = index + 1;
                if ((uint)next >= (uint)span.Length || !TomlCodes.IsLf(span[next]))
                {
                    return ReadDouble();
                }
            }
        }
        else if (sequenceReader.Remaining != span.Length)
        {
            return ReadDouble();
        }

        if (hasUnderscore && index > 64)
        {
            return ReadDouble();
        }

        Advance(index);
        var bytes = span.Slice(0, index);
        return hasUnderscore ? ParseDoubleWithUnderscore(bytes) : TomlFloat.Parse(bytes);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int SkipDigits(ReadOnlySpan<byte> span, int index, ref bool hasUnderscore)
    {
        var start = index;
        while ((uint)index < (uint)span.Length)
        {
            var ch = span[index];
            if (!TomlCodes.IsNumber(ch))
            {
                if (ch != TomlCodes.Symbol.UNDERSCORE || index == start)
                {
                    break;
                }
                index++;

                if ((uint)index >= (uint)span.Length || !TomlCodes.IsNumber(span[index]))
                {
                    return -1;
                }
                hasUnderscore = true;
            }
            index++;
        }

        return index == start ? -1 : index;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static TomlFloat ParseDoubleWithUnderscore(ReadOnlySpan<byte> bytes)
    {
        var writer = new SpanWriter(stackalloc byte[64]);
        for (var i = 0; i < bytes.Length; i++)
        {
            var ch = bytes[i];
            if (ch != TomlCodes.Symbol.UNDERSCORE)
            {
                writer.Write(ch);
            }
        }

        return TomlFloat.Parse(writer.WrittenSpan);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsNumericValueEnd(byte ch)
    {
        const ulong BitMask0 = (1UL << TomlCodes.Symbol.TAB) | (1UL << TomlCodes.Symbol.LINEFEED) | (1UL << TomlCodes.Symbol.SPACE) | (1UL << TomlCodes.Symbol.NUMBERSIGN) | (1UL << TomlCodes.Symbol.COMMA);
        const ulong BitMask1 = (1UL << (TomlCodes.Symbol.RIGHTSQUAREBRACKET - 64)) | (1UL << (TomlCodes.Symbol.RIGHTBRACES - 64));

        return ch < 128 && (((ch < 64 ? BitMask0 : BitMask1) >> ch) & 1) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsSimilarDateOrTimeFormat(ReadOnlySpan<byte> span)
    {
        if ((uint)span.Length > 4)
        {
            return span[2] == TomlCodes.Symbol.COLON || (span[4] == TomlCodes.Symbol.MINUS && (span[3] | 0x20) != TomlCodes.Alphabet.e);
        }

        return (uint)span.Length > 2 && span[2] == TomlCodes.Symbol.COLON;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlValue ReadDateOrNumericValue()
    {
        if (TryReadDateOrDateTime(out var value))
        {
            return value;
        }

        return ReadNumericValueOrDateSlow();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlValue ReadTimeOrNumericValue()
    {
        if (TryReadTime(out var value))
        {
            return value;
        }
        return ReadNumericValueOrDateSlow();
    }

    private bool TryReadDateOrDateTime([NotNullWhen(true)] out TomlValue? value)
    {
        var span = sequenceReader.UnreadSpan;
        // Check YYYY-MM-DD format
        if (!IsYearMonthDay(span)) 
        {
            value = null;
            return false;
        }

        if (IsDateTimeEnd(span, TomlCodes.DateTime.LocalDateFormatLength))
        {
            Advance(TomlCodes.DateTime.LocalDateFormatLength);
            value = TomlLocalDate.Parse(span.Slice(0, TomlCodes.DateTime.LocalDateFormatLength));
            return true;
        }

        if (span.Length < TomlCodes.DateTime.LocalDateTimeOptionFormatLength)
        {
            value = null;
            return false;
        }

        // Check YYYY-MM-DD[Tt ]HH:MM[:SS[.sss]][Z|(+|-)HH:MM] format
        var delimiter = span[10];
        if ((delimiter | 0x20) != TomlCodes.Alphabet.t && delimiter != TomlCodes.Symbol.SPACE)
        {
            value = null;
            return false;
        }
        if (!IsHourMinute(span.Slice(11)))
        {
            value = null;
            return false;
        }

        // Check for optional seconds and fractional seconds
        int index = TomlCodes.DateTime.LocalDateTimeOptionFormatLength;
        var hasSeconds = (uint)index < (uint)span.Length && span[index] == TomlCodes.Symbol.COLON;
        if (hasSeconds)
        {
            index = SkipSeconds(span, index);
            if (index < 0)
            {
                value = null;
                return false;
            }
        }
        else if (!spec.AllowSecondsOmissionInTime)
        {
            value = null;
            return false;
        }
        
        // Check for optional offset
        var hasOffset = false;
        if ((uint)index < (uint)span.Length)
        {
            var ch = span[index];
            if ((ch | 0x20) == TomlCodes.Alphabet.z)
            {
                hasOffset = true;
                index++;
            }
            else if (TomlCodes.IsPlusOrMinusSign(ch))
            {
                if (!IsHourMinute(span.Slice(index + 1)))
                {
                    value = null;
                    return false;
                }
                hasOffset = true;
                index += 6;
            }
        }

        if (!IsDateTimeEnd(span, index))
        {
            value = null;
            return false;
        }

        // Successfully parsed a date-time value
        Advance(index);
        var bytes = span.Slice(0, index);
        if (hasSeconds)
        {
            value = hasOffset ? TomlOffsetDateTime.Parse(bytes) : TomlLocalDateTime.Parse(bytes);
        }
        else
        {
            value = hasOffset ? TomlOffsetDateTime.ParseToOmitSeconds(bytes) : TomlLocalDateTime.ParseToOmitSeconds(bytes);
        }
        return true;
    }

    private bool TryReadTime([NotNullWhen(true)] out TomlValue? value)
    {
        var span = sequenceReader.UnreadSpan;
        // Check HH:MM[:SS[.sss]] format
        if (!IsHourMinute(span)) 
        {
            value = null;
            return false;
        }

        // Check for optional seconds and fractional seconds
        int index = TomlCodes.DateTime.LocalTimeOptionFormatLength;
        var hasSeconds = (uint)index < (uint)span.Length && span[index] == TomlCodes.Symbol.COLON;
        if (hasSeconds)
        {
            index = SkipSeconds(span, index);
            if (index < 0) 
            {
                value = null;
                return false;
            }
        }
        else if (!spec.AllowSecondsOmissionInTime)
        {
            value = null;
            return false;
        }

        if (!IsDateTimeEnd(span, index)) 
        {
            value = null;
            return false;
        }

        // Successfully parsed a time value
        Advance(index);
        var bytes = span.Slice(0, index);
        value = hasSeconds ? TomlLocalTime.Parse(bytes) : TomlLocalTime.ParseToOmitSeconds(bytes);
        return true;
    }

    private static bool IsYearMonthDay(ReadOnlySpan<byte> span)
    {
        if ((uint)span.Length > 9)
        {
            return TomlCodes.IsNumber(span[0]) &&
                TomlCodes.IsNumber(span[1]) &&
                TomlCodes.IsNumber(span[2]) &&
                TomlCodes.IsNumber(span[3]) &&
                TomlCodes.IsMinusSign(span[4]) &&
                TomlCodes.IsNumber(span[5]) &&
                TomlCodes.IsNumber(span[6]) &&
                TomlCodes.IsMinusSign(span[7]) &&
                TomlCodes.IsNumber(span[8]) &&
                TomlCodes.IsNumber(span[9]);
        }

        return false;
    }

    private static bool IsHourMinute(ReadOnlySpan<byte> span)
    {
        if ((uint)span.Length > 4)
        {
            return TomlCodes.IsNumber(span[0]) &&
                TomlCodes.IsNumber(span[1]) &&
                TomlCodes.IsColon(span[2]) &&
                TomlCodes.IsNumber(span[3]) &&
                TomlCodes.IsNumber(span[4]);
        }
        return false;
    }

    private static int SkipSeconds(ReadOnlySpan<byte> span, int index)
    {
        index += 2;
        if ((uint)index >= (uint)span.Length || !TomlCodes.IsNumber(span[index - 1]) || !TomlCodes.IsNumber(span[index]))
            return -1;

        index++;
        if ((uint)index < (uint)span.Length && span[index] == TomlCodes.Symbol.DOT)
        {
            var fractionStart = ++index;
            while ((uint)index < (uint)span.Length && TomlCodes.IsNumber(span[index]))
            {
                index++;
            }
            if (index == fractionStart)
                return -1;
        }

        return index;
    }

    private bool IsDateTimeEnd(ReadOnlySpan<byte> span, int index)
    {
        if ((uint)index >= (uint)span.Length)
            return sequenceReader.Remaining == span.Length;

        var ch = span[index];
        var next = index + 1;
        if (ch == TomlCodes.Symbol.CARRIAGE)
        {
            return (uint)next < (uint)span.Length && TomlCodes.IsLf(span[next]);
        }
        if (ch == TomlCodes.Symbol.SPACE && index == 10)
        {
            if (!sequenceReader.IsFullSpan)
            {
                return false;
            }
            return (uint)next >= (uint)span.Length || span[next] == TomlCodes.Symbol.CARRIAGE || IsNumericValueEnd(span[next]);
        }
        return IsNumericValueEnd(ch);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlValue ReadNumericValueOrDateSlow()
    {
        // First, a length check is performed.
        var remainingLength = sequenceReader.Remaining;
        if (spec.AllowSecondsOmissionInTime)
        {
            if (remainingLength >= TomlCodes.DateTime.LocalTimeOptionFormatLength &&
                TryReadDateTimeOrDateOrTime(TomlCodes.DateTime.LocalTimeOptionFormatLength, out var tomlValue))
            {
                return tomlValue;
            }
        }
        else
        {
            if (remainingLength >= TomlCodes.DateTime.LocalTimeFormatLength &&
                TryReadDateTimeOrDateOrTime(TomlCodes.DateTime.LocalTimeFormatLength, out var tomlValue))
            {
                return tomlValue;
            }
        }

        var index = 1;
        while (TryPeek(index++, out var ch))
        {
            switch (ch)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    goto BREAK;
                case TomlCodes.Symbol.DOT:
                case TomlCodes.Alphabet.E:
                case TomlCodes.Alphabet.e:
                    return ReadDouble();
            }
        }
    BREAK:
        // decimal
        return ReadDecimalNumeric();
    }

    internal TomlValue ReadNumericValueOrDateIfLeadingZero()
    {
        // check hexadecimal, octal, or binary
        if (TryPeek(1, out var prefix))
        {
            switch (prefix)
            {
                case TomlCodes.Alphabet.x:
                    return ReadHexNumeric();
                case TomlCodes.Alphabet.o:
                    return ReadOctalNumeric();
                case TomlCodes.Alphabet.b:
                    return ReadBinaryNumeric();
                case TomlCodes.Symbol.DOT: // 0. ...
                case TomlCodes.Alphabet.e: // 0e ...
                case TomlCodes.Alphabet.E: // 0E ...
                    return ReadDouble();
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA: // 0,
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET: // 0]
                case TomlCodes.Symbol.RIGHTBRACES: // 0}
                case TomlCodes.Symbol.NUMBERSIGN: // 0#
                    Advance(1); // 0
                    return TomlInteger.Zero;
                case TomlCodes.Symbol.CARRIAGE:
                    if (TryPeek(2, out var lf) && TomlCodes.IsLf(lf))
                    {
                        Advance(1); // 0
                        return TomlInteger.Zero;
                    }
                    return ExceptionHelper.NotReturnThrow<TomlValue, byte>(ExceptionHelper.ThrowIncorrectCompactEscapeCharacters, lf);
                case var alphabet when TomlCodes.IsAlphabet(alphabet):
                    return ExceptionHelper.NotReturnThrow<TomlValue, byte>(ExceptionHelper.ThrowIncorrectCompactEscapeCharacters, alphabet);
            }
        }
        else
        {
            Advance(1); // 0
            return TomlInteger.Zero;
        }

        if (TryPeek(2, out var colon) && TomlCodes.IsColon(colon))
        {
            if (TryReadTime(out var value))
            {
                return value;
            }
        }
        else
        {
            if (TryReadDateOrDateTime(out var value))
            {
                return value;
            }
        }

        var minimumLength = spec.AllowSecondsOmissionInTime ? TomlCodes.DateTime.LocalTimeOptionFormatLength : TomlCodes.DateTime.LocalTimeFormatLength;
        if (TryReadDateTimeOrDateOrTime(minimumLength, out var tomlValue))
        {
            return tomlValue;
        }

        ExceptionHelper.ThrowIncorrectTomlFormat();
        return default;
    }

    private bool TryReadDateTimeOrDateOrTime(int minimumLength, [NotNullWhen(true)] out TomlValue? tomlValue)
    {
        // check localtime or localdatetime
        if (TryPeek(2, out var colon) && TomlCodes.IsColon(colon))
        {
            if (sequenceReader.IsFullSpan)
            {
                if (TryReadUntilWhiteSpaceOrNewLineOrCommaOrEndOfArrayForDateTime(minimumLength, out var span))
                {
                    tomlValue = ReadLocalTime(span);
                    return true;
                }
            }
            else
            {
                if (ExistNoNewLineAndComment(minimumLength))
                {
                    var consumed = sequenceReader.Consumed;
                    var bufferWriter2 = RecycleArrayPoolBufferWriter<byte>.Rent();
                    try
                    {
                        WriteUntilWhiteSpaceOrNewLineOrCommaOrEndOfArrayForDateTime(bufferWriter2);
                        if (bufferWriter2.WrittenSpan.Length >= minimumLength)
                        {
                            tomlValue = ReadLocalTime(bufferWriter2.WrittenSpan);
                            return true;
                        }
                    }
                    finally
                    {
                        RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter2);
                    }

                    // Not a time: give the bytes back so that the caller can read them as a number.
                    Rewind(sequenceReader.Consumed - consumed);
                }
            }
        }
        // A '-' that follows 'e' is the sign of a float exponent (1.5e-3), not a date delimiter.
        else if (TryPeek(4, out var hyphen) && TomlCodes.IsHyphen(hyphen) && !(TryPeek(3, out var exponent) && ((exponent | 0x20) == TomlCodes.Alphabet.e)))
        {
            if (sequenceReader.IsFullSpan)
            {
                if (TryReadUntilWhiteSpaceOrNewLineOrCommaOrEndOfArrayForDateTime(TomlCodes.DateTime.LocalDateFormatLength, out var span))
                {
                    // local date
                    if (TryReadLocalDate(span, out var localDate))
                    {
                        tomlValue = localDate;
                        return true;
                    }

                    if (span.Length > TomlCodes.DateTime.LocalDateFormatLength)
                    {
                        tomlValue = ReadLocalDateTimeOrOffset(span);
                        return true;
                    }
                }
            }
            else
            {
                if (ExistNoNewLineAndComment(TomlCodes.DateTime.LocalDateFormatLength))
                {
                    var consumed = sequenceReader.Consumed;
                    var bufferWriter2 = RecycleArrayPoolBufferWriter<byte>.Rent();
                    try
                    {
                        WriteUntilWhiteSpaceOrNewLineOrCommaOrEndOfArrayForDateTime(bufferWriter2);
                        // local date
                        if (TryReadLocalDate(bufferWriter2.WrittenSpan, out var localDate))
                        {
                            tomlValue = localDate;
                            return true;
                        }

                        if (bufferWriter2.WrittenSpan.Length > TomlCodes.DateTime.LocalDateFormatLength)
                        {
                            tomlValue = ReadLocalDateTimeOrOffset(bufferWriter2.WrittenSpan);
                            return true;
                        }

                    }
                    finally
                    {
                        RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter2);
                    }

                    // Not a date: give the bytes back so that the caller can read them as a number.
                    Rewind(sequenceReader.Consumed - consumed);
                }
            }
        }

        tomlValue = null;
        return false;
    }

    internal TomlValue ReadNumericValueIfLeadingSign()
    {
        if (TryPeek(1, out var ch))
        {
            if (ch == TomlCodes.Number.Zero)
            {
                if (TryPeek(2, out var ch2))
                {
                    switch (ch2)
                    {
                        case TomlCodes.Symbol.DOT: // 0. ...
                        case TomlCodes.Alphabet.e: // 0e ...
                        case TomlCodes.Alphabet.E: // 0E ...
                            return ReadDouble();
                        case TomlCodes.Symbol.TAB:
                        case TomlCodes.Symbol.SPACE:
                        case TomlCodes.Symbol.LINEFEED:
                        case TomlCodes.Symbol.COMMA: // 0,
                        case TomlCodes.Symbol.RIGHTSQUAREBRACKET: // 0]
                        case TomlCodes.Symbol.RIGHTBRACES: // 0}
                        case TomlCodes.Symbol.NUMBERSIGN: // 0#
                            Advance(2); // 0
                            return TomlInteger.Zero;
                        case TomlCodes.Symbol.CARRIAGE:
                            if (TryPeek(3, out var lf) && TomlCodes.IsLf(lf))
                            {
                                Advance(2); // 0
                                return TomlInteger.Zero;
                            }
                            return ExceptionHelper.NotReturnThrow<TomlValue, byte>(ExceptionHelper.ThrowIncorrectCompactEscapeCharacters, lf);
                        case var alphabet when TomlCodes.IsAlphabet(alphabet):
                            return ExceptionHelper.NotReturnThrow<TomlValue, byte>(ExceptionHelper.ThrowIncorrectCompactEscapeCharacters, alphabet);
                    }
                }
                else
                {
                    Advance(2); // +0 or -0
                    return TomlInteger.Zero;
                }
            }
            else if (ch == TomlCodes.Alphabet.i)
            {
                return ReadDoubleInf(true);
            }
            else if (ch == TomlCodes.Alphabet.n)
            {
                return ReadDoubleNan(true);
            }
        }
        else
        {
            ExceptionHelper.ThrowIncorrectTomlIntegerFormat();
        }

        var index = 1;
        while (TryPeek(index++, out var ch3))
        {
            switch (ch3)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    return ReadDecimalNumeric();
                case TomlCodes.Symbol.DOT:
                case TomlCodes.Alphabet.E:
                case TomlCodes.Alphabet.e:
                    return ReadDouble();
            }
        }

        // If EOF, read as integer.
        return ReadDecimalNumeric();
    }

    private bool ExistNoNewLineAndComment(int length)
    {
        if (sequenceReader.Remaining < length)
            return false;

        var index = 0;
        while (index < length && TryPeek(index++, out var ch))
        {
            switch (ch)
            {
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.NUMBERSIGN:
                    return false;
            }
        }
        return true;
    }

    private TomlInteger ReadDecimalNumeric()
    {
        var writer = new SpanWriter(stackalloc byte[32]);

        var plusOrMinusSign = false;
        if (TryPeek(out var plusOrMinusCh) && TomlCodes.IsPlusOrMinusSign(plusOrMinusCh))
        {
            plusOrMinusSign = true;
            writer.Write(plusOrMinusCh);
            Advance(1);
        }

        if (TryPeek(out var firstCh) && TomlCodes.IsUnderScore(firstCh))
        {
            ExceptionHelper.ThrowUnderscoreUsedConsecutively();
        }

        var underscore = false;
        while (TryPeek(out var ch))
        {
            if (TomlCodes.IsNumber(ch))
            {
                underscore = false;
                writer.Write(ch);
                Advance(1);
                continue;
            }

            switch (ch)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    goto BREAK;
                case TomlCodes.Symbol.UNDERSCORE:
                    // Each underscore is not surrounded by at least one digit on each side.
                    if (underscore) ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                    underscore = true;
                    Advance(1);
                    continue;
                default:
                    return ExceptionHelper.NotReturnThrow<TomlInteger, byte>(ExceptionHelper.ThrowEscapeCharactersIncluded, ch);
            }
        }
    BREAK:

        if (underscore)
            ExceptionHelper.ThrowUnderscoreIsUsedAtTheEnd();

        var writingSpan = writer.WrittenSpan;
        if (plusOrMinusSign)
        {
            if (writingSpan.Length > 2)
            {
                // +00 or -01
                if (writingSpan.At(1) == TomlCodes.Number.Zero)
                    ExceptionHelper.ThrowIncorrectTomlIntegerFormat();
            }
        }
        else
        {
            if (writingSpan.Length > 1)
            {
                // 00 or 01
                if (writingSpan.At(0) == TomlCodes.Number.Zero)
                    ExceptionHelper.ThrowIncorrectTomlIntegerFormat();

            }
        }

        return TomlInteger.Parse(writingSpan);
    }

    private TomlInteger ReadHexNumeric()
    {
        Advance(2); // 0x
        if (TryPeek(out var firstCh))
        {
            if (!TomlCodes.IsHex(firstCh))
            {
                if (TomlCodes.IsUnderScore(firstCh))
                    ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                ExceptionHelper.ThrowIncorrectTomlIntegerHexadecimalFormat();
            }
        }
        else
        {
            ExceptionHelper.ThrowIncorrectTomlIntegerHexadecimalFormat();
        }

        var writer = new SpanWriter(stackalloc byte[32]);

        var underscore = false;
        while (TryPeek(out var ch))
        {
            if (TomlCodes.IsHex(ch))
            {
                underscore = false;
                if (ch != TomlCodes.Number.Zero || writer.Written != 0)
                    writer.Write(ch);
                Advance(1);
                continue;
            }

            switch (ch)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    goto BREAK;
                case TomlCodes.Symbol.UNDERSCORE:
                    // Each underscore is not surrounded by at least one digit on each side.
                    if (underscore) ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                    underscore = true;
                    Advance(1);
                    continue;
                default:
                    return ExceptionHelper.NotReturnThrow<TomlInteger, byte>(ExceptionHelper.ThrowEscapeCharactersIncluded, ch);
            }

        BREAK:
            break;
        }

        if (underscore)
            ExceptionHelper.ThrowUnderscoreIsUsedAtTheEnd();

        return TomlInteger.ParseHex(writer.WrittenSpan);
    }

    private TomlInteger ReadOctalNumeric()
    {
        Advance(2); // 0o
        if (TryPeek(out var firstCh))
        {
            if (!TomlCodes.IsOctal(firstCh))
            {
                if (TomlCodes.IsUnderScore(firstCh))
                    ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                ExceptionHelper.ThrowIncorrectTomlIntegerOctalFormat();
            }
        }
        else
        {
            ExceptionHelper.ThrowIncorrectTomlIntegerOctalFormat();
        }

        var writer = new SpanWriter(stackalloc byte[32]);

        var underscore = false;
        while (TryPeek(out var ch))
        {
            if (TomlCodes.IsOctal(ch))
            {
                underscore = false;
                if (ch != TomlCodes.Number.Zero || writer.Written != 0)
                    writer.Write(ch);
                Advance(1);
                continue;
            }

            switch (ch)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    goto BREAK;
                case TomlCodes.Symbol.UNDERSCORE:
                    // Each underscore is not surrounded by at least one digit on each side.
                    if (underscore) ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                    underscore = true;
                    Advance(1);
                    continue;
                default:
                    return ExceptionHelper.NotReturnThrow<TomlInteger, byte>(ExceptionHelper.ThrowEscapeCharactersIncluded, ch);
            }

        BREAK:
            break;
        }

        if (underscore)
            ExceptionHelper.ThrowUnderscoreIsUsedAtTheEnd();

        return TomlInteger.ParseOctal(writer.WrittenSpan);
    }

    private TomlInteger ReadBinaryNumeric()
    {
        Advance(2); // 0b
        if (TryPeek(out var firstCh))
        {
            if (!TomlCodes.IsBinary(firstCh))
            {
                if (TomlCodes.IsUnderScore(firstCh))
                    ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                ExceptionHelper.ThrowIncorrectTomlIntegerBinaryFormat();
            }
        }
        else
        {
            ExceptionHelper.ThrowIncorrectTomlIntegerBinaryFormat();
        }

        var writer = new SpanWriter(stackalloc byte[64]);

        var underscore = false;
        while (TryPeek(out var ch))
        {
            if (TomlCodes.IsBinary(ch))
            {
                underscore = false;
                if (ch != TomlCodes.Number.Zero || writer.Written != 0)
                    writer.Write(ch);
                Advance(1);
                continue;
            }

            switch (ch)
            {
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.SPACE:
                case TomlCodes.Symbol.CARRIAGE:
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    goto BREAK;
                case TomlCodes.Symbol.UNDERSCORE:
                    // Each underscore is not surrounded by at least one digit on each side.
                    if (underscore) ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                    underscore = true;
                    Advance(1);
                    continue;
                default:
                    return ExceptionHelper.NotReturnThrow<TomlInteger, byte>(ExceptionHelper.ThrowEscapeCharactersIncluded, ch);
            }

        BREAK:
            break;
        }

        if (underscore)
            ExceptionHelper.ThrowUnderscoreIsUsedAtTheEnd();

        return TomlInteger.ParseBinary(writer.WrittenSpan);
    }

    private TomlFloat ReadDouble()
    {
        byte[]? rentedBuffer = null;
        var writer = new SpanWriter(stackalloc byte[64]);
        try
        {
            if (TryPeek(out var plusOrMinusCh) && TomlCodes.IsPlusOrMinusSign(plusOrMinusCh))
            {
                writer.Write(plusOrMinusCh);
                Advance(1);
            }

            if (TryPeek(out var firstNumberCh))
            {
                switch (firstNumberCh)
                {
                    case TomlCodes.Symbol.UNDERSCORE:
                        return ExceptionHelper.NotReturnThrow<TomlFloat>(ExceptionHelper.ThrowUnderscoreUsedFirst);
                    case TomlCodes.Symbol.DOT:
                        return ExceptionHelper.NotReturnThrow<TomlFloat>(ExceptionHelper.ThrowDotIsUsedFirst);
                    case var zero when zero == TomlCodes.Number.Zero:
                        if (TryPeek(1, out var secondNumberCh))
                        {
                            switch (secondNumberCh)
                            {
                                case TomlCodes.Symbol.DOT: // 0.1 ..
                                case TomlCodes.Alphabet.e: // 0e...
                                case TomlCodes.Alphabet.E: // 0E...
                                    break;
                                default:
                                    ExceptionHelper.ThrowIncorrectTomlFloatFormat();
                                    break;
                            }
                        }
                        break;
                }
            }

            var number = false;
            var sign = false;
            var underline = false;
            var dot = false;
            var exp = false;
            while (TryPeek(out var ch))
            {
                if (TomlCodes.IsNumber(ch))
                {
                    number = true;
                    underline = false;
                    if (!writer.TryWrite(ch)) goto GROW;
                    Advance(1);
                    continue;
                }

                switch (ch)
                {
                    case TomlCodes.Symbol.UNDERSCORE:
                        if (!number) ExceptionHelper.ThrowUnderscoreUsedWhereNotSurroundedByNumbers();
                        // Each underscore is not surrounded by at least one digit on each side.
                        if (underline) ExceptionHelper.ThrowUnderscoreUsedConsecutively();
                        number = false;
                        underline = true;
                        Advance(1);
                        continue;
                    case TomlCodes.Symbol.DOT:
                        if (!number) ExceptionHelper.ThrowDotIsUsedWhereNotSurroundedByNumbers();
                        if (dot) ExceptionHelper.ThrowDotsAreUsedMoreThanOnce();
                        if (exp) ExceptionHelper.ThrowDecimalPointIsPresentAfterTheExponentialPartE();
                        number = false;
                        dot = true;
                        if (!writer.TryWrite(ch)) goto GROW;
                        Advance(1);
                        continue;
                    case TomlCodes.Alphabet.e:
                    case TomlCodes.Alphabet.E:
                        if (!number) ExceptionHelper.ThrowExponentPartUsedWhereNotSurroundedByNumbers();
                        if (exp) ExceptionHelper.ThrowTheExponentPartUsedMoreThanOnce();
                        number = false;
                        sign = false;
                        exp = true;
                        if (!writer.TryWrite(ch)) goto GROW;
                        Advance(1);
                        continue;
                    case TomlCodes.Symbol.PLUS:
                    case TomlCodes.Symbol.MINUS:
                        if (!exp || sign) ExceptionHelper.ThrowIncorrectPositiveAndNegativeSigns();
                        number = false;
                        sign = true;
                        if (!writer.TryWrite(ch)) goto GROW;
                        Advance(1);
                        continue;
                    case TomlCodes.Symbol.TAB:
                    case TomlCodes.Symbol.SPACE:
                    case TomlCodes.Symbol.CARRIAGE:
                    case TomlCodes.Symbol.LINEFEED:
                    case TomlCodes.Symbol.COMMA:
                    case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                    case TomlCodes.Symbol.RIGHTBRACES:
                    case TomlCodes.Symbol.NUMBERSIGN:
                        goto BREAK;
                    default:
                        return ExceptionHelper.NotReturnThrow<TomlFloat, byte>(ExceptionHelper.ThrowEscapeCharactersIncluded, ch);
                }

            BREAK:
                break;

            GROW:
                rentedBuffer = GrowFloatBuffer(writer.WrittenSpan, rentedBuffer);
                writer = new SpanWriter(rentedBuffer, writer.Written);
                writer.Write(ch);
                Advance(1);
            }

            if (underline)
                ExceptionHelper.ThrowUnderscoreIsUsedAtTheEnd();

            var writingSpan = writer.WrittenSpan;
            switch (writingSpan[^1])
            {
                case TomlCodes.Symbol.UNDERSCORE:
                    ExceptionHelper.ThrowUnderscoreIsUsedAtTheEnd();
                    break;
                case TomlCodes.Symbol.DOT:
                    ExceptionHelper.ThrowDotIsUsedAtTheEnd();
                    break;
                case TomlCodes.Alphabet.e:
                case TomlCodes.Alphabet.E:
                    ExceptionHelper.ThrowExponentPartIsUsedAtTheEnd();
                    break;
                case TomlCodes.Symbol.PLUS:
                case TomlCodes.Symbol.MINUS:
                    ExceptionHelper.ThrowIncorrectPositiveAndNegativeSigns();
                    break;
            }

            return TomlFloat.Parse(writingSpan);
        }
        finally
        {
            if (rentedBuffer is not null)
                ArrayPool<byte>.Shared.Return(rentedBuffer);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static byte[] GrowFloatBuffer(scoped ReadOnlySpan<byte> written, byte[]? rentedBuffer)
    {
        if (written.Length >= Array.MaxLength)
            ExceptionHelper.ThrowOverflowDuringParsingOfNumericTypes();

        var buffer = ArrayPool<byte>.Shared.Rent((int)Math.Min((uint)written.Length * 2, (uint)Array.MaxLength));
        written.CopyTo(buffer);
        if (rentedBuffer is not null)
            ArrayPool<byte>.Shared.Return(rentedBuffer);

        return buffer;
    }

    internal TomlFloat ReadDoubleInf(bool prefixedWithPlusOrMinus)
    {
        if (prefixedWithPlusOrMinus)
        {
            if (sequenceReader.Length < sequenceReader.Consumed + 4) ExceptionHelper.ThrowIncorrectTomlFloatFormat();

            if (sequenceReader.TryFullSpan(4, out var span))
            {
                var i = Unsafe.ReadUnaligned<int>(ref MemoryMarshal.GetReference<byte>(span));
                switch (i)
                {
                    case 1718511915:
                        return TomlFloat.Inf;
                    case 1718511917:
                        return TomlFloat.NInf;
                }
            }
            else
            {
                return ReadDoublePrefixedInfSlow(ref sequenceReader);
            }
        }
        else
        {
            if (sequenceReader.Length < sequenceReader.Consumed + 3) ExceptionHelper.ThrowIncorrectTomlFloatFormat();

            if (sequenceReader.TryFullSpan(3, out var span))
            {
                if (span.SequenceEqual("inf"u8))
                {
                    return TomlFloat.Inf;
                }
            }
            else
            {
                return ReadDoubleInfSlow(ref sequenceReader);
            }
        }

        ExceptionHelper.ThrowIncorrectTomlFloatFormat();
        return default!;

        [MethodImpl(MethodImplOptions.NoInlining)]
        TomlFloat ReadDoublePrefixedInfSlow(ref Utf8SequenceReader sequenceReader)
        {
            var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
            try
            {
                if (sequenceReader.TryGetbytes(4, bufferWriter))
                {
                    var i = Unsafe.ReadUnaligned<int>(ref MemoryMarshal.GetReference<byte>(bufferWriter.WrittenSpan));
                    switch (i)
                    {
                        case 1718511915:
                            return TomlFloat.Inf;
                        case 1718511917:
                            return TomlFloat.NInf;
                    }
                }
                ExceptionHelper.ThrowIncorrectTomlFloatFormat();
                return default!;
            }
            finally
            {
                RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        TomlFloat ReadDoubleInfSlow(ref Utf8SequenceReader sequenceReader)
        {
            var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
            try
            {
                if (sequenceReader.TryGetbytes(3, bufferWriter) && bufferWriter.WrittenSpan.SequenceEqual("inf"u8))
                {
                    return TomlFloat.Inf;
                }
                ExceptionHelper.ThrowIncorrectTomlFloatFormat();
                return default!;
            }
            finally
            {
                RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
            }
        }
    }

    internal TomlFloat ReadDoubleNan(bool prefixedWithPlusOrMinus)
    {
        if (prefixedWithPlusOrMinus)
        {
            if (sequenceReader.Length < sequenceReader.Consumed + 4) ExceptionHelper.ThrowIncorrectTomlFloatFormat();

            if (sequenceReader.TryFullSpan(4, out var span))
            {
                var i = Unsafe.ReadUnaligned<int>(ref MemoryMarshal.GetReference<byte>(span));
                switch (i)
                {
                    case 1851878955:
                        return TomlFloat.Nan;
                    case 1851878957:
                        return TomlFloat.PNan;
                }
            }
            else
            {
                return ReadDoublePrefixedNanSlow(ref sequenceReader);
            }
        }
        else
        {
            if (sequenceReader.Length < sequenceReader.Consumed + 3) ExceptionHelper.ThrowIncorrectTomlFloatFormat();

            if (sequenceReader.TryFullSpan(3, out var span))
            {
                if (span.SequenceEqual("nan"u8))
                {
                    return TomlFloat.Nan;
                }
            }
            else
            {
                return ReadDoubleNanSlow(ref sequenceReader);
            }
        }

        ExceptionHelper.ThrowIncorrectTomlFloatFormat();
        return default!;

        [MethodImpl(MethodImplOptions.NoInlining)]
        TomlFloat ReadDoublePrefixedNanSlow(ref Utf8SequenceReader sequenceReader)
        {
            var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
            try
            {
                if (sequenceReader.TryGetbytes(4, bufferWriter))
                {
                    var i = Unsafe.ReadUnaligned<int>(ref MemoryMarshal.GetReference<byte>(bufferWriter.WrittenSpan));
                    switch (i)
                    {
                        case 1851878955:
                            return TomlFloat.Nan;
                        case 1851878957:
                            return TomlFloat.PNan;
                    }
                }

                ExceptionHelper.ThrowIncorrectTomlFloatFormat();
                return default!;
            }
            finally
            {
                RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        TomlFloat ReadDoubleNanSlow(ref Utf8SequenceReader sequenceReader)
        {
            var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
            try
            {
                if (sequenceReader.TryGetbytes(3, bufferWriter) && bufferWriter.WrittenSpan.SequenceEqual("nan"u8))
                {
                    return TomlFloat.Nan;
                }

                ExceptionHelper.ThrowIncorrectTomlFloatFormat();
                return default!;
            }
            finally
            {
                RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
            }
        }
    }

    private TomlValue ReadLocalDateTimeOrOffset(ReadOnlySpan<byte> bytes)
    {
        // offset datetime
        if (bytes.Length >= TomlCodes.DateTime.OffsetDateTimeZFormatLength)
        {
            if ((bytes[^1] | 0x20) == TomlCodes.Alphabet.z)
            {
                return ReadOffsetDateTime(bytes);
            }
            else if (TomlCodes.IsDot(bytes[19]))
            {
                var index = 20;
                while ((uint)index < (uint)bytes.Length)
                {
                    var c = bytes[index++];
                    if (TomlCodes.IsPlusOrMinusSign(c)) break;
                }
                if (index < bytes.Length)
                {
                    return ReadOffsetDateTimeByNumber(bytes);
                }
            }
            else if (TomlCodes.IsPlusOrMinusSign(bytes[19]))
            {
                return ReadOffsetDateTimeByNumber(bytes);
            }
        }

        if (spec.AllowSecondsOmissionInTime && bytes.Length >= TomlCodes.DateTime.OffsetDateTimeZOptionFormatLength)
        {
            if ((bytes[^1] | 0x20) == TomlCodes.Alphabet.z)
            {
                return ReadOffsetDateTimeToOmitSeconds(bytes);
            }
            else if (TomlCodes.IsPlusOrMinusSign(bytes[16]))
            {
                return ReadOffsetDateTimeByNumberToOmitSeconds(bytes);
            }

        }

        if (bytes.Length < TomlCodes.DateTime.LocalDateTimeFormatLength)
        {
            // If there is no seconds omission option, always fail.
            if (!spec.AllowSecondsOmissionInTime)
            {
                ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
            }
            return ReadLocalDateTimeToOmitSeconds(bytes);
        }

        // local date time
        return ReadLocalDateTime(bytes);
    }

    private TomlLocalDateTime ReadLocalDateTime(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < TomlCodes.DateTime.LocalDateTimeFormatLength)
            ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

        if (!TomlCodes.IsNumber(bytes[18])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

        var delimiter2 = bytes[10];
        if (!(TomlCodes.IsWhiteSpace(delimiter2) || (delimiter2 | 0x20) == TomlCodes.Alphabet.t))
            ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[11])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[12])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[13])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[14])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[15])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[16])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[17])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

        if (bytes.Length > TomlCodes.DateTime.LocalDateTimeFormatLength)
        {
            if (!TomlCodes.IsDot(bytes[19])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

            var dot = true;
            var index = 20;
            while (index < bytes.Length)
            {
                if (!TomlCodes.IsNumber(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
                dot = false;
            }
            if (dot) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        }

        return TomlLocalDateTime.Parse(bytes);
    }

    private TomlLocalDateTime ReadLocalDateTimeToOmitSeconds(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != TomlCodes.DateTime.LocalDateTimeOptionFormatLength)
            ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

        var delimiter = bytes[10];
        if (!(TomlCodes.IsWhiteSpace(delimiter) || (delimiter | 0x20) == TomlCodes.Alphabet.t))
            ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[11])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[12])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[13])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[14])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[15])) ExceptionHelper.ThrowIncorrectTomlLocalDateTimeFormat();

        return TomlLocalDateTime.ParseToOmitSeconds(bytes);
    }

    private bool TryReadLocalDate(ReadOnlySpan<byte> bytes, [NotNullWhen(true)] out TomlLocalDate? value)
    {
        if (bytes.Length == TomlCodes.DateTime.LocalDateFormatLength)
        {
            if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();
            if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlLocalDateFormat();

            value = TomlLocalDate.Parse(bytes);
            return true;
        }
        value = null;
        return false;
    }

    private TomlLocalTime ReadLocalTime(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < TomlCodes.DateTime.LocalTimeFormatLength)
        {
            // allow seconds omission from TOML v1.1.0
            if (!spec.AllowSecondsOmissionInTime)
            {
                ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
            }

            if (bytes.Length != TomlCodes.DateTime.LocalTimeOptionFormatLength)
                ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();

            if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
            if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
            if (!TomlCodes.IsColon(bytes[2])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
            if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
            if (!TomlCodes.IsNumber(bytes[4])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();

            return TomlLocalTime.ParseToOmitSeconds(bytes);
        }

        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsColon(bytes[2])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsNumber(bytes[4])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsColon(bytes[5])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        if (!TomlCodes.IsNumber(bytes[7])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();

        if (bytes.Length > TomlCodes.DateTime.LocalTimeFormatLength)
        {
            if (!TomlCodes.IsDot(bytes[8])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
            var index = 9;
            var dot = true;
            while (index < bytes.Length)
            {
                if (!TomlCodes.IsNumber(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
                dot = false;
            }

            if (dot) ExceptionHelper.ThrowIncorrectTomlLocalTimeFormat();
        }
        return TomlLocalTime.Parse(bytes);
    }

    private TomlOffsetDateTime ReadOffsetDateTime(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < TomlCodes.DateTime.OffsetDateTimeZFormatLength)
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if ((bytes[^1] | 0x20) != TomlCodes.Alphabet.z)
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!(TomlCodes.IsWhiteSpace(bytes[10]) || (bytes[10] | 0x20) == TomlCodes.Alphabet.t))
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[11])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[12])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[13])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[14])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[15])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[16])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[17])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[18])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        // YYYY-MM-DDTHH:MM:SS.ssssZ is valid, but YYYY-MM-DDTHH:MM:SS.Z is not.
        if (TomlCodes.IsDot(bytes[19]))
        {
            var index = 20;
            var dot = true;
            while (index < bytes.Length - 1)
            {
                if (!TomlCodes.IsNumber(bytes[index++]))
                    ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

                dot = false;
            }
            if (dot) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        }
        else if (bytes.Length != TomlCodes.DateTime.OffsetDateTimeZFormatLength)
        {
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        }

        return TomlOffsetDateTime.Parse(bytes);
    }

    private TomlOffsetDateTime ReadOffsetDateTimeToOmitSeconds(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != TomlCodes.DateTime.OffsetDateTimeZOptionFormatLength)
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if ((bytes[^1] | 0x20) != TomlCodes.Alphabet.z)
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!(TomlCodes.IsWhiteSpace(bytes[10]) || (bytes[10] | 0x20) == TomlCodes.Alphabet.t))
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[11])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[12])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[13])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[14])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[15])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        return TomlOffsetDateTime.ParseToOmitSeconds(bytes);
    }

    private TomlOffsetDateTime ReadOffsetDateTimeByNumber(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < TomlCodes.DateTime.OffsetDateTimeZFormatLength)
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        var delimiter = bytes[10];
        if (!(TomlCodes.IsWhiteSpace(delimiter) || (delimiter | 0x20) == TomlCodes.Alphabet.t))
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[11])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[12])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[13])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[14])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[15])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[16])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[17])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[18])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if (TomlCodes.IsPlusOrMinusSign(bytes[19]))
        {
            // YYYY-MM-DDTHH:MM:SS+HH:MM
            if (bytes.Length != TomlCodes.DateTime.LocalDateTimeFormatLength + 6)
                ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

            if (!TomlCodes.IsNumber(bytes[20])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsNumber(bytes[21])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsColon(bytes[22])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsNumber(bytes[23])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsNumber(bytes[24])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        }
        else if (TomlCodes.IsDot(bytes[19]))
        {
            var index = 20;
            while (index < bytes.Length)
            {
                var c = bytes[index++];
                if (!TomlCodes.IsNumber(c))
                {
                    if (TomlCodes.IsPlusOrMinusSign(c)) break;
                    ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
                }
            }
            // YYYY-MM-DDTHH:MM:SS.+HH:MM has no digit in the fraction.
            if (index == 21 || bytes.Length != index + 5)
                ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

            if (!TomlCodes.IsNumber(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsNumber(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsColon(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsNumber(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
            if (!TomlCodes.IsNumber(bytes[index++])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        }

        return TomlOffsetDateTime.Parse(bytes);
    }

    private TomlOffsetDateTime ReadOffsetDateTimeByNumberToOmitSeconds(ReadOnlySpan<byte> bytes)
    {
        // YYYY-MM-DDTHH:MM+HH:MM
        if (bytes.Length != TomlCodes.DateTime.LocalDateTimeOptionFormatLength + 6)
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if (!TomlCodes.IsNumber(bytes[0])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[1])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[2])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[3])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[4])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[5])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[6])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsHyphen(bytes[7])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[8])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[9])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        var delimiter = bytes[10];
        if (!(TomlCodes.IsWhiteSpace(delimiter) || (delimiter | 0x20) == TomlCodes.Alphabet.t))
            ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[11])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[12])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[13])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[14])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[15])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        if (!TomlCodes.IsPlusOrMinusSign(bytes[16])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[17])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[18])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsColon(bytes[19])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[20])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();
        if (!TomlCodes.IsNumber(bytes[21])) ExceptionHelper.ThrowIncorrectTomlOffsetDateTimeFormat();

        return TomlOffsetDateTime.ParseToOmitSeconds(bytes);
    }

    private bool TryReadUntilWhiteSpaceOrNewLineOrCommaOrEndOfArrayForDateTime(int minimumLength, out ReadOnlySpan<byte> value)
    {
        var currentSpan = sequenceReader.UnreadSpan;
        var totalLength = 0;
        var delimiterSpace = false;

        for (var index = 0; index < currentSpan.Length; index++)
        {
            var ch = currentSpan[index];
            switch (ch)
            {
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                    goto BREAK;
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    goto BREAK;
                case TomlCodes.Symbol.SPACE:
                    if (index == 10) // space or T
                    {
                        // The space is the date/time delimiter only if a time follows it,
                        // so it is not counted until the next byte has been seen.
                        delimiterSpace = true;
                        continue;
                    }
                    goto BREAK;
                case TomlCodes.Symbol.CARRIAGE:
                    if (delimiterSpace)
                    {
                        goto BREAK;
                    }
                    if (index + 1 < currentSpan.Length && TomlCodes.IsLf(currentSpan[index + 1]))
                    {
                        goto BREAK;
                    }
                    ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                    value = [];
                    return false;
                default:
                    if (delimiterSpace)
                    {
                        totalLength++; // the delimiter space
                        delimiterSpace = false;
                    }
                    totalLength++;
                    continue;
            }
        }


    BREAK:
        if (minimumLength > totalLength)
        {
            value = [];
            return false;
        }
        sequenceReader.TryFullSpan(totalLength, out var bytes);
        value = bytes;
        return true;
    }

    private void WriteUntilWhiteSpaceOrNewLineOrCommaOrEndOfArrayForDateTime(ArrayPoolBufferWriter<byte> bufferWriter)
    {
        var firstPosition = sequenceReader.Consumed;
        var delimiterSpace = false;

        while (TryPeek(out var ch))
        {
            switch (ch)
            {
                case TomlCodes.Symbol.LINEFEED:
                case TomlCodes.Symbol.COMMA:
                    goto BREAK;
                case TomlCodes.Symbol.TAB:
                case TomlCodes.Symbol.RIGHTSQUAREBRACKET:
                case TomlCodes.Symbol.RIGHTBRACES:
                case TomlCodes.Symbol.NUMBERSIGN:
                    if (delimiterSpace)
                    {
                        Rewind(1);
                    }
                    goto BREAK;
                case TomlCodes.Symbol.SPACE:
                    if (sequenceReader.Consumed - firstPosition == 10) // space or T
                    {
                        delimiterSpace = true;
                        Advance(1);
                        continue;
                    }
                    goto BREAK;
                case TomlCodes.Symbol.CARRIAGE:
                    if (delimiterSpace)
                    {
                        goto BREAK;
                    }
                    if (TryPeek(1, out var linebreakCh) && TomlCodes.IsLf(linebreakCh))
                    {
                        goto BREAK;
                    }
                    ExceptionHelper.ThrowEscapeCharactersIncluded(ch);
                    return;
                default:
                    if (delimiterSpace)
                    {
                        bufferWriter.Write(TomlCodes.Symbol.SPACE);
                        bufferWriter.Write(ch);
                        delimiterSpace = false;
                    }
                    else
                    {
                        bufferWriter.Write(ch);
                    }
                    Advance(1);
                    continue;
            }
        BREAK:
            break;
        }
    }

    internal struct TrueMarker { }
    internal struct FalseMarker { }

    private struct TableHeaderMarker { }
    private struct NotTableHeaderMarker { }

    internal struct ThrowControlCharacterMarker { }
    internal struct NotThrowControlCharacterMarker { }
}
