using CsToml.Values;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace CsToml.Error;

internal static class ExceptionHelper
{
    internal static T NotReturnThrow<T>(Action errorAction)
    {
        errorAction();
        return default!; // no return
    }

    internal static T NotReturnThrow<T, T2>(Action<T2> errorAction, T2 args)
    {
        errorAction(args);
        return default!; // no return
    }

    [DoesNotReturn]
    internal static void ThrowException(string argumentExceptionMessage)
    {
        throw new CsTomlException(argumentExceptionMessage);
    }

    [DoesNotReturn]
    internal static void ThrowException(string argumentExceptionMessage, Exception? innerException)
    {
        throw new CsTomlException(argumentExceptionMessage, innerException);
    }

    [DoesNotReturn]
    internal static void ThrowNotSupported(string function)
    {
        ThrowException($"{function} is not supported.");
    }

    [DoesNotReturn]
    internal static void ThrowEndOfFileReached()
    {
        ThrowException($@"Reached end of file during processing.");
    }

    [DoesNotReturn]
    internal static void ThrowEndOfFileReachedAfterKey()
    {
        ThrowException($@"Reached end of file after key.");
    }

    [DoesNotReturn]
    internal static void ThrowInvalidAdvance()
    {
        ThrowException($@"Cannot advance past the end of the buffer.");
    }

    [DoesNotReturn]
    internal static void ThrowInvalidByteIncluded()
    {
        ThrowException($@"Invalid byte was included.");
    }

    [DoesNotReturn]
    internal static void ThrowBufferTooSmallFailed()
    {
        ThrowException($@"Destination buffer is Too Small to fail.");
    }

    [DoesNotReturn]
    internal static void ThrowBufferCapacityExceeded()
    {
        ThrowException($@"Cannot grow the buffer beyond the maximum array length.");
    }

    [DoesNotReturn]
    internal static void ThrowFailedToParseToNumeric()
    {
        ThrowException($@"Failed to parse to numeric type because it is not syntactically valid.");
    }

    [DoesNotReturn]
    internal static void ThrowInvalidUnicodeScalarValue()
    {
        ThrowException($@"It contains code points that are not Unicode scalar values (U+0000 to U+D7FF and U+E000 to U+10FFFF).");
    }

    [DoesNotReturn]
    internal static void ThrowDeserializationFailed(string message)
    {
        ThrowException($@"Deserialization failed: {message}");
    }

    [DoesNotReturn]
    internal static void ThrowEscapeCharactersIncluded(byte unknownByte)
    {
        ThrowException($@"Escape characters {unknownByte} were included.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectCompactEscapeCharacters(byte unknownByte)
    {
        ThrowException($@"An invalid escape characters {unknownByte} were included.");
    }

    [DoesNotReturn]
    internal static void ThrowOverflowDuringParsingOfNumericTypes()
    {
        ThrowException($@"The value set is too large or too small.");
    }

    [DoesNotReturn]
    internal static void ThrowOverflowCount()
    {
        ThrowException($@"Value has overflowed.");
    }

    [DoesNotReturn]
    internal static void ThrowNumericConversionFailed(byte unknownByte)
    {
        ThrowException($@"{unknownByte} is a character that cannot be converted to a number.");
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void ThrowTypeMismatch(TomlValueType actualType, string requestedType)
    {
        if (actualType == TomlValueType.Empty)
        {
            ThrowException($"There is no value to get as {requestedType}.");
        }
        ThrowException($"A TOML {actualType} value cannot be retrieved as {requestedType}.");
    }

    [DoesNotReturn]
    internal static void ThrowNoValue()
    {
        ThrowException($@"There is no value.");
    }

    [DoesNotReturn]
    internal static void ThrowUnexpectedValueFound()
    {
        ThrowException($@"Unexpected value found.");
    }

    [DoesNotReturn]
    internal static void ThrowUnexpectedContentAfterValue()
    {
        ThrowException($@"Only whitespace, newlines and comments are allowed after the value.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlFormat()
    {
        ThrowException($@"Failed due to incorrect formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowNotSeparatedByCommas()
    {
        ThrowException($@"Values are not separated by commas.");
    }

    [DoesNotReturn]
    internal static void ThrowTheArrayIsNotClosedWithClosingBrackets()
    {
        ThrowException($@"The array is not closed with closing brackets.");
    }

    [DoesNotReturn]
    internal static void ThrowMaxDepthExceeded(int maxDepth)
    {
        ThrowException($@"The maximum depth of {maxDepth} for nested tables and arrays has been exceeded. Change CsTomlSerializerOptions.MaxDepth to allow deeper nesting.");
    }

    [DoesNotReturn]
    internal static void ThrowInsufficientExecutionStack()
    {
        ThrowException($@"Tables and arrays are nested too deeply for the remaining stack space.");
    }

    [DoesNotReturn]
    internal static void ThrowInlineTableIsNotClosedWithClosingCurlyBrackets()
    {
        ThrowException($@"InlineTable is not closed with closing curly brackets.");
    }

    [DoesNotReturn]
    internal static void ThrowTableHeaderIsNotClosedWithClosingBrackets()
    {
        ThrowException($@"Table Header is not closed with closing brackets.");
    }

    [DoesNotReturn]
    internal static void ThrowArrayOfTablesHeaderIsNotClosedWithClosingBrackets()
    {
        ThrowException($@"Array Of Tables Header is not closed with closing brackets.");
    }

    [DoesNotReturn]
    internal static void ThrowNotTurnIntoTable(string tableName)
    {
        ThrowException($@"Cannot be a table because the value is already defined in '{tableName}'");
    }

    [DoesNotReturn]
    internal static void ThrowTheKeyIsDefinedAsTable()
    {
        ThrowException($@"The key is already defined as a table.");
    }

    [DoesNotReturn]
    internal static void ThrowTheKeyIsDefinedAsArrayOfTables()
    {
        ThrowException($@"Keys are already defined as an array of tables.");
    }

    [DoesNotReturn]
    internal static void ThrowTheArrayOfTablesIsDefinedAsTable(string tableName)
    {
        ThrowException($@"The array of tables '{tableName}' is already defined as a table.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrect16bitCodePoint()
    {
        ThrowException($@"An incomplete '\uXXXX' escape sequence is specified.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrect32bitCodePoint()
    {
        ThrowException($@"An incomplete '\UXXXXXXXX' escape sequence is specified.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectPositiveAndNegativeSigns()
    {
        ThrowException($@" '+' or '-' are included in incorrect positions.");
    }

    [DoesNotReturn]
    internal static void ThrowThreeOrMoreQuotationMarks()
    {
        ThrowException($@"Three or more quotation marks are used in a string.");
    }

    [DoesNotReturn]
    internal static void ThrowInvalidEscapeSequence()
    {
        ThrowException($@"An invalid escape sequence was included.");
    }

    [DoesNotReturn]
    internal static void ThrowNoEqualAfterTheKey()
    {
        ThrowException($@"There was no ""="" after key.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectFormattingOfFloatingNumbers()
    {
        ThrowException($@"Failed due to incorrect formatting of floating numbers.");
    }

    [DoesNotReturn]
    internal static void ThrowConsecutiveQuotationMarksOf3()
    {
        ThrowException($@"Three or more quotation marks are written consecutively.");
    }

    [DoesNotReturn]
    internal static void ThrowConsecutiveSingleQuotationMarksOf3()
    {
        ThrowException($@"Three or more single quotes written consecutively.");
    }

    [DoesNotReturn]
    internal static void ThrowTheEndIsNotClosedInThreeSingleQuotationMarks()
    {
        ThrowException("The end is not enclosed in three single quotation marks");
    }

    [DoesNotReturn]
    internal static void ThrowKeyIsDefined(TomlDottedKey keyName)
    {
        ThrowException($@"Key '{keyName.Utf16String}' is already defined.");
    }

    [DoesNotReturn]
    internal static void ThrowTableHeaderIsDefined(string keyName)
    {
        ThrowException($@"Table Header '{keyName}' is already defined.");
    }

    [DoesNotReturn]
    internal static void ThrowTableHeaderIsDefinedAsArrayOfTables(string keyName)
    {
        ThrowException($@"Table Header '{keyName}' is already defined as Array of Tables.");
    }

    // Sub-table defined before parent of table or array of tables
    [DoesNotReturn]
    internal static void ThrowOrderOfSubtableDefinitions(string tableName)
    {
        ThrowException($@"Sub-table '{tableName}' defined before parent of table or array of tables.");
    }

    [DoesNotReturn]
    internal static void ThrowUnderscoreUsedFirst()
    {
        ThrowException($@"Underscores are used first.");
    }

    [DoesNotReturn]
    internal static void ThrowUnderscoreUsedConsecutively()
    {
        ThrowException($@"Underscores are used consecutively.");
    }

    [DoesNotReturn]
    internal static void ThrowCommasAreUsedMoreThanOnce()
    {
        ThrowException($@"Commas are used more than once.");
    }

    [DoesNotReturn]
    internal static void ThrowTheCommaIsDefinedFirst()
    {
        ThrowException($@"The comma is defined first.");
    }

    [DoesNotReturn]
    internal static void ThrowDotsAreUsedMoreThanOnce()
    {
        ThrowException($@"Dots are used more than once.");
    }

    [DoesNotReturn]
    internal static void ThrowTheDotIsDefinedFirst()
    {
        ThrowException($@"The dot is defined first.");
    }

    [DoesNotReturn]
    internal static void ThrowTheExponentPartUsedMoreThanOnce()
    {
        ThrowException($@"The exponent part e is used more than once.");
    }

    [DoesNotReturn]
    internal static void ThrowDecimalPointIsPresentAfterTheExponentialPartE()
    {
        ThrowException($@"A decimal point is present after the exponential part e");
    }

    [DoesNotReturn]
    internal static void ThrowUnderscoreIsUsedAtTheEnd()
    {
        ThrowException($@"Underscores are used at the end.");
    }

    [DoesNotReturn]
    internal static void ThrowDotIsUsedAtTheEnd()
    {
        ThrowException($@"Dot is used at the end.");
    }

    [DoesNotReturn]
    internal static void ThrowKeysAreNotJoinedByDots()
    {
        ThrowException($@"Keys are not joined by dots.");
    }

    [DoesNotReturn]
    internal static void ThrowKeyisNotSpecifiedAfterDot()
    {
        ThrowException($@"Key is not specified after dot.");
    }

    [DoesNotReturn]
    internal static void ThrowExponentPartIsUsedAtTheEnd()
    {
        ThrowException($@"Exponent part is used at the end.");
    }

    [DoesNotReturn]
    internal static void ThrowSignIsUsedAtTheEnd()
    {
        ThrowException($@"Sign is used at the end.");
    }

    [DoesNotReturn]
    internal static void ThrowUnderscoreUsedWhereNotSurroundedByNumbers()
    {
        ThrowException($@"Underscores are used where they are not surrounded by numbers.");
    }

    [DoesNotReturn]
    internal static void ThrowDotIsUsedWhereNotSurroundedByNumbers()
    {
        ThrowException($@"Dot is used where they are not surrounded by numbers.");
    }

    [DoesNotReturn]
    internal static void ThrowExponentPartUsedWhereNotSurroundedByNumbers()
    {
        ThrowException($@"Exponent part are used where they are not surrounded by numbers.");
    }

    [DoesNotReturn]
    internal static void ThrowDotIsUsedFirst()
    {
        ThrowException($@"Dot is used first.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlBooleanFormat()
    {
        ThrowException($@"Failed due to incorrect Boolean formatting.");
    }


    [DoesNotReturn]
    internal static void ThrowIncorrectTomlStringFormat()
    {
        ThrowException($@"Failed due to incorrect String formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlIntegerFormat()
    {
        ThrowException($@"Failed due to incorrect Integer formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlIntegerBinaryFormat()
    {
        ThrowException($@"Failed due to incorrect formatting of binary integers.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlIntegerOctalFormat()
    {
        ThrowException($@"Failed due to incorrect formatting of octal integers.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlIntegerHexadecimalFormat()
    {
        ThrowException($@"Failed due to incorrect formatting of hexadecimal integers.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlFloatFormat()
    {
        ThrowException($@"Failed due to incorrect Float formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlLocalDateTimeFormat()
    {
        ThrowException($@"Failed due to incorrect local DateTime formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlLocalDateFormat()
    {
        ThrowException($@"Failed due to incorrect local Date formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlLocalTimeFormat()
    {
        ThrowException($@"Failed due to incorrect local Time formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlOffsetDateTimeFormat()
    {
        ThrowException($@"Failed due to incorrect offset DateTime formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowIncorrectTomlInlineTableFormat()
    {
        ThrowException($@"Failed due to incorrect inline Table formatting.");
    }

    [DoesNotReturn]
    internal static void ThrowOverflow(Type t)
    {
        ThrowException($"value is not representable by {t}.");
    }

    [DoesNotReturn]
    internal static void ThrowArgumentOutOfRangeExceptionWhenCreating<T>(ArgumentOutOfRangeException innerException)
    {
        ThrowException($"ArgumentOutOfRangeException was thrown when creating {typeof(T)}.", innerException);
    }

    [DoesNotReturn]
    internal static void ThrowBasicStringsIsNotClosedWithClosingQuotationMarks()
    {
        ThrowException($@"Basic strings is not closed with closing quotation marks.");
    }

    [DoesNotReturn]
    internal static void ThrowMultilineBasicStringsIsNotClosedWithClosingThreeQuotationMarks()
    {
        ThrowException($@"Multi-line Basic strings is not closed with closing three quotation marks.");
    }

    [DoesNotReturn]
    internal static void ThrowLiteralStringsIsNotClosedWithClosingQuoted()
    {
        ThrowException($@"Literal strings is not closed with closing single quotes.");
    }

    [DoesNotReturn]
    internal static void ThrowInvalidCodePoints()
    {
        ThrowException($@"This byte array contains invalid Unicode code points.");
    }

    [DoesNotReturn]
    internal static void ThrowBareKeyIsEmpty()
    {
        ThrowException($@"Bare keys is empty.");
    }

    [DoesNotReturn]
    internal static void ThrowBareKeyContainsInvalid(byte ch)
    {
        ThrowException($@"Bare keys contains an invalid string '{ch}'.");
    }

    [DoesNotReturn]
    internal static void ThrowKeyContainsInvalid(byte ch)
    {
        ThrowException($@"Key contains an invalid string '{ch}'.");
    }

    [DoesNotReturn]
    internal static void ThrowTableHeaderContainsInvalid(byte ch)
    {
        ThrowException($@"Table Header contains an invalid string '{ch}'.");
    }

    [DoesNotReturn]
    internal static void ThrowArrayOfTablesHeaderContainsInvalid(byte ch)
    {
        ThrowException($@"Array Of Tables Header contains an invalid string '{ch}'.");
    }

    [DoesNotReturn]
    internal static void ThrowNotRegisteredInResolver<T>()
    {
        ThrowNotRegisteredInResolver(typeof(T));
    }

    [DoesNotReturn]
    internal static void ThrowNotRegisteredInResolver(Type type)
    {
        ThrowException($@"{type.FullName} is not registered in Resolver.");
    }

    [DoesNotReturn]
    internal static void ThrowSerializationFailed(Type type)
    {
        ThrowException($@"Cannot serialize to {type}.");
    }

    [DoesNotReturn]
    internal static void ThrowRootArrayNotSupported()
    {
        ThrowException("An array cannot be the root of a TOML document.");
    }

    [DoesNotReturn]
    internal static void ThrowSerializationFailedAsKey(Type type)
    {
        ThrowException($@"Cannot serialize to {type} as a key.");
    }

    [DoesNotReturn]
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void ThrowDeserializationFailed(Type type, in TomlDocumentNode node)
    {
        var actualType = node.Table != null ? "Table" : node.ValueType.ToString();
        ThrowException($"Cannot deserialize a TOML {actualType} value to {type}.");
    }

    [DoesNotReturn]
    internal static void ThrowInvalidTupleCount()
    {
        ThrowException($@"Invalid Tuple count.");
    }

    [DoesNotReturn]
    internal static void ThrowOutOfMemory()
    {
        ThrowException($"Out of memory exception.");
    }

    [DoesNotReturn]
    internal static void ThrowTrailingCommaIsNotAllowed()
    {
        ThrowException($@"After the last key/value pair in an inline table, a trailing comma is not allowed.");
    }

    [DoesNotReturn]
    internal static void ThrowUninitializedKey()
    {
        ThrowException("The key is uninitialized.");
    }
}
