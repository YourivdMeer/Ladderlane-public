using System.Globalization;
using FactorySim.Core.Iec;
using FactorySim.Core.Localization;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 66: what a user types for a live value, and how a value is written back; per type, with the messages.</summary>
public class IecLiteralTests
{
    private static object? Ok(IecType type, string text)
    {
        IecLiteralResult result = IecLiteral.Parse(type, text);
        Assert.True(result.Ok, $"'{text}' for {type}: {result.Error?.Code} {(result.Error is null ? string.Empty : IecMessages.Text(result.Error, Strings.Empty))}");
        return result.Value;
    }

    private static IecDiagnostic Fails(IecType type, string text)
    {
        IecLiteralResult result = IecLiteral.Parse(type, text);
        Assert.False(result.Ok, $"'{text}' for {type} should not be accepted (value {result.Value})");
        Assert.Null(result.Value);
        Assert.Equal(IecSeverity.Error, result.Error!.Severity);
        return result.Error;
    }

    // ---------------------------------------------------------------- BOOL

    [Theory]
    [InlineData("TRUE", true)]
    [InlineData("true", true)]
    [InlineData("  False ", false)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("BOOL#TRUE", true)]
    [InlineData("BOOL#0", false)]
    public void A_BOOL_takes_TRUE_FALSE_1_and_0(string text, bool expected)
    {
        Assert.Equal(expected, Ok(IecType.Bool, text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("2")]
    [InlineData("ja")]
    [InlineData("TRUE FALSE")]
    [InlineData("-1")]
    [InlineData("1.0")]
    public void A_BOOL_refuses_anything_else_with_a_message_that_names_the_type_and_an_example(string text)
    {
        IecDiagnostic error = Fails(IecType.Bool, text);
        Assert.Equal(IecCodes.ValueInvalid, error.Code);
        Assert.Equal(new object?[] { text.Trim(), "BOOL", "TRUE/FALSE" }, error.Args);
        string message = IecMessages.Text(error, Strings.Empty);
        Assert.Contains("BOOL", message);
        Assert.Contains("TRUE/FALSE", message);
    }

    // ---------------------------------------------------------------- whole numbers

    [Fact]
    public void An_INT_takes_plain_signed_based_and_typed_numbers()
    {
        Assert.Equal(42L, Ok(IecType.Int, "42"));
        Assert.Equal(-42L, Ok(IecType.Int, "-42"));
        Assert.Equal(7L, Ok(IecType.Int, "+7"));
        Assert.Equal(-5L, Ok(IecType.Int, " - 5 "));
        Assert.Equal(255L, Ok(IecType.Int, "16#FF"));
        Assert.Equal(10L, Ok(IecType.Int, "2#1010"));
        Assert.Equal(63L, Ok(IecType.Int, "8#77"));
        Assert.Equal(1000L, Ok(IecType.Int, "1_000"));
        Assert.Equal(5L, Ok(IecType.Int, "INT#5"));
        Assert.Equal(-5L, Ok(IecType.Int, "int#-5"));
    }

    [Theory]
    [InlineData("SINT", -128, 127)]
    [InlineData("INT", -32768, 32767)]
    [InlineData("DINT", -2147483648L, 2147483647L)]
    [InlineData("USINT", 0, 255)]
    [InlineData("UINT", 0, 65535)]
    [InlineData("UDINT", 0, 4294967295L)]
    [InlineData("BYTE", 0, 255)]
    [InlineData("WORD", 0, 65535)]
    [InlineData("DWORD", 0, 4294967295L)]
    public void A_whole_number_type_takes_its_lowest_and_highest_value_and_nothing_beyond(string name, long low, long high)
    {
        IecType type = IecType.FromName(name)!;
        Assert.Equal(low, Ok(type, low.ToString(CultureInfo.InvariantCulture)));
        Assert.Equal(high, Ok(type, high.ToString(CultureInfo.InvariantCulture)));

        string tooHigh = (high + 1).ToString(CultureInfo.InvariantCulture);
        IecDiagnostic error = Fails(type, tooHigh);
        Assert.Equal(IecCodes.ValueOutOfRange, error.Code);
        Assert.Equal(new object?[] { tooHigh, name, low.ToString(CultureInfo.InvariantCulture), high.ToString(CultureInfo.InvariantCulture) }, error.Args);

        string tooLow = (low - 1).ToString(CultureInfo.InvariantCulture);
        Assert.Equal(IecCodes.ValueOutOfRange, Fails(type, tooLow).Code);
    }

    [Fact]
    public void A_number_that_does_not_fit_in_64_bits_is_out_of_range_not_a_vague_error()
    {
        IecDiagnostic error = Fails(IecType.Dint, "99999999999999999999");
        Assert.Equal(IecCodes.ValueOutOfRange, error.Code);
        string message = IecMessages.Text(error, Strings.Empty);
        Assert.Contains("DINT", message);
        Assert.Contains("-2147483648", message);
        Assert.Contains("2147483647", message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("1,5")]
    [InlineData("5 6")]
    [InlineData("5abc")]
    [InlineData("--5")]
    [InlineData("T#5s")]
    [InlineData("TRUE")]
    [InlineData("DINT#5")]
    [InlineData("16#")]
    [InlineData("2#12")]
    public void A_whole_number_type_refuses_what_is_no_whole_number(string text)
    {
        IecDiagnostic error = Fails(IecType.Int, text);
        Assert.Equal(IecCodes.ValueInvalid, error.Code);
        Assert.Equal("INT", error.Args[1]);
        Assert.Equal("42", error.Args[2]);
    }

    [Fact]
    public void A_bit_row_takes_hex_and_refuses_a_sign()
    {
        Assert.Equal(255L, Ok(IecType.Byte, "16#FF"));
        Assert.Equal(65535L, Ok(IecType.Word, "16#FFFF"));
        Assert.Equal(4294967295L, Ok(IecType.Dword, "16#FFFFFFFF"));
        Assert.Equal(IecCodes.ValueOutOfRange, Fails(IecType.Byte, "-1").Code);
        Assert.Equal("16#FF", Fails(IecType.Byte, "xyz").Args[2]);
    }

    // ---------------------------------------------------------------- REAL

    [Fact]
    public void A_REAL_takes_a_point_an_exponent_and_a_whole_number()
    {
        Assert.Equal(1.5, Ok(IecType.Real, "1.5"));
        Assert.Equal(2.0, Ok(IecType.Real, "2"));
        Assert.Equal(-0.25, Ok(IecType.Real, "-0.25"));
        Assert.Equal(1000.0, Ok(IecType.Real, "1e3"));
        Assert.Equal(0.01, Ok(IecType.Lreal, "1.0E-2"));
        Assert.Equal(1.5, Ok(IecType.Lreal, "LREAL#1.5"));
        Assert.Equal(IecCodes.ValueInvalid, Fails(IecType.Lreal, "REAL#1.5").Code);
    }

    [Fact]
    public void A_REAL_is_rounded_to_32_bits_like_the_program_does_and_an_LREAL_is_not()
    {
        Assert.Equal((double)(float)1.1, Ok(IecType.Real, "1.1"));
        Assert.NotEqual(1.1, Ok(IecType.Real, "1.1"));
        Assert.Equal(1.1, Ok(IecType.Lreal, "1.1"));
    }

    [Fact]
    public void A_REAL_beyond_32_bits_is_out_of_range_and_an_LREAL_takes_it()
    {
        Assert.Equal(IecCodes.ValueOutOfRange, Fails(IecType.Real, "1e39").Code);
        Assert.Equal(1e39, Ok(IecType.Lreal, "1e39"));
        Assert.Equal(IecCodes.ValueOutOfRange, Fails(IecType.Lreal, "1e999").Code);
    }

    [Theory]
    [InlineData("1,5")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1.")]
    [InlineData(".5")]
    [InlineData("1.5.2")]
    [InlineData("TRUE")]
    [InlineData("T#1s")]
    public void A_REAL_refuses_a_comma_and_other_text_and_says_to_use_a_point(string text)
    {
        IecDiagnostic error = Fails(IecType.Real, text);
        Assert.Equal(IecCodes.ValueInvalid, error.Code);
        Assert.Equal("1.5", error.Args[2]);
    }

    [Fact]
    public void The_culture_of_the_app_does_not_change_how_a_REAL_is_read()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            Assert.Equal(1.5, Ok(IecType.Real, "1.5"));
            Assert.Equal(IecCodes.ValueInvalid, Fails(IecType.Real, "1,5").Code);
            Assert.Equal("1.5", IecLiteral.Format(IecType.Real, PlcValue.Of(1.5)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    // ---------------------------------------------------------------- TIME

    [Theory]
    [InlineData("T#2s300ms", 2300L)]
    [InlineData("T#1h30m", 5_400_000L)]
    [InlineData("TIME#5s", 5000L)]
    [InlineData("t#0ms", 0L)]
    [InlineData("T#-1s", -1000L)]
    [InlineData("T#1d", 86_400_000L)]
    [InlineData("T#1.5s", 1500L)]
    [InlineData("T#24d", 2_073_600_000L)]
    public void A_TIME_takes_the_notation_of_the_code(string text, long milliseconds)
    {
        Assert.Equal(milliseconds, Ok(IecType.Time, text));
    }

    [Fact]
    public void A_TIME_has_a_range_of_its_own_in_milliseconds()
    {
        IecDiagnostic error = Fails(IecType.Time, "T#25d");
        Assert.Equal(IecCodes.ValueOutOfRange, error.Code);
        Assert.Equal("TIME", error.Args[1]);
        Assert.Equal("T#-24d20h31m23s648ms", error.Args[2]);
        Assert.Equal("T#24d20h31m23s647ms", error.Args[3]);
        Assert.Equal(2_147_483_647L, Ok(IecType.Time, "T#24d20h31m23s647ms"));
        Assert.Equal(-2_147_483_648L, Ok(IecType.Time, "T#-24d20h31m23s648ms"));
        Assert.Equal(IecCodes.ValueOutOfRange, Fails(IecType.Time, "T#24d20h31m23s648ms").Code);
    }

    [Theory]
    [InlineData("2300")]
    [InlineData("T#")]
    [InlineData("T#2x")]
    [InlineData("T#2s 3s")]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("TRUE")]
    [InlineData("")]
    public void A_TIME_refuses_a_bare_number_and_a_broken_literal(string text)
    {
        IecDiagnostic error = Fails(IecType.Time, text);
        Assert.Equal(IecCodes.ValueInvalid, error.Code);
        Assert.Equal("T#2s300ms", error.Args[2]);
    }

    // ---------------------------------------------------------------- messages

    [Fact]
    public void The_message_follows_the_language_and_has_the_place_of_the_text()
    {
        IecDiagnostic error = Fails(IecType.Int, "abc");
        Assert.Equal(1, error.Origin.Line);
        Assert.Equal(3, error.Origin.Length);
        string dutch = IecMessages.Text(error, Strings.Empty);
        Assert.Contains("‘abc’", dutch);
        Assert.Contains("INT", dutch);
        Assert.Contains("42", dutch);
        Assert.Equal("‘abc’ is geen geldige waarde voor een INT. Schrijf bijvoorbeeld 42.", dutch);
    }

    [Fact]
    public void Each_type_has_an_example_that_is_itself_accepted_and_the_unknown_type_has_none()
    {
        foreach (IecType type in IecType.All)
        {
            string example = IecLiteral.Example(type);
            Assert.NotEmpty(example);
            string first = example.Split('/')[0];
            Assert.True(IecLiteral.Parse(type, first).Ok, $"{type}: {first}");
        }

        Assert.Equal(string.Empty, IecLiteral.Example(IecType.Unknown));
        Assert.False(IecLiteral.Parse(IecType.Unknown, "1").Ok);
    }

    // ---------------------------------------------------------------- Format

    [Theory]
    [InlineData("BOOL", 1L, "TRUE")]
    [InlineData("BOOL", 0L, "FALSE")]
    [InlineData("INT", 42L, "42")]
    [InlineData("INT", -7L, "-7")]
    [InlineData("UDINT", 4294967295L, "4294967295")]
    [InlineData("BYTE", 255L, "16#FF")]
    [InlineData("WORD", 0L, "16#0")]
    [InlineData("DWORD", 4294967295L, "16#FFFFFFFF")]
    [InlineData("TIME", 0L, "T#0ms")]
    [InlineData("TIME", 1L, "T#1ms")]
    [InlineData("TIME", 1000L, "T#1s")]
    [InlineData("TIME", 2300L, "T#2s300ms")]
    [InlineData("TIME", 5_400_000L, "T#1h30m")]
    [InlineData("TIME", 90_061_001L, "T#1d1h1m1s1ms")]
    [InlineData("TIME", -1000L, "T#-1s")]
    public void A_whole_value_is_written_in_the_notation_of_the_code(string name, long value, string expected)
    {
        Assert.Equal(expected, IecLiteral.Format(IecType.FromName(name)!, PlcValue.Of(value)));
    }

    [Theory]
    [InlineData(1.5, "1.5")]
    [InlineData(2.0, "2.0")]
    [InlineData(0.0, "0.0")]
    [InlineData(-0.25, "-0.25")]
    [InlineData(100000.0, "100000.0")]
    public void A_REAL_always_shows_a_decimal_point(double value, string expected)
    {
        Assert.Equal(expected, IecLiteral.Format(IecType.Real, PlcValue.Of(value)));
        Assert.Equal(expected, IecLiteral.Format(IecType.Lreal, PlcValue.Of(value)));
    }

    [Fact]
    public void A_REAL_is_shown_with_the_digits_of_32_bits_and_an_LREAL_with_those_of_64()
    {
        double asReal = (double)(float)0.1;
        Assert.Equal("0.1", IecLiteral.Format(IecType.Real, PlcValue.Of(asReal)));
        Assert.Equal("0.1", IecLiteral.Format(IecType.Lreal, PlcValue.Of(0.1)));
        Assert.NotEqual("0.1", IecLiteral.Format(IecType.Lreal, PlcValue.Of(asReal)));
        Assert.Equal("NaN", IecLiteral.Format(IecType.Real, PlcValue.Of(double.NaN)));
        Assert.Equal("INF", IecLiteral.Format(IecType.Real, PlcValue.Of(double.PositiveInfinity)));
        Assert.Equal("-INF", IecLiteral.Format(IecType.Real, PlcValue.Of(double.NegativeInfinity)));
    }

    [Fact]
    public void A_value_written_and_read_again_is_the_same_value()
    {
        var samples = new (IecType Type, PlcValue Value)[]
        {
            (IecType.Bool, PlcValue.Of(true)), (IecType.Bool, PlcValue.Of(false)),
            (IecType.Int, PlcValue.Of(-32768L)), (IecType.Dint, PlcValue.Of(2147483647L)), (IecType.Udint, PlcValue.Of(4294967295L)),
            (IecType.Byte, PlcValue.Of(171L)), (IecType.Dword, PlcValue.Of(3735928559L)),
            (IecType.Time, PlcValue.Of(0L)), (IecType.Time, PlcValue.Of(123456789L)), (IecType.Time, PlcValue.Of(-2147483648L)),
            (IecType.Real, PlcValue.Of((double)(float)3.14159)), (IecType.Real, PlcValue.Of((double)(float)1e30)), (IecType.Real, PlcValue.Of((double)(float)-1.5e-20)),
            (IecType.Lreal, PlcValue.Of(0.1)), (IecType.Lreal, PlcValue.Of(1e300)), (IecType.Lreal, PlcValue.Of(2.0)),
        };

        foreach ((IecType type, PlcValue value) in samples)
        {
            string text = IecLiteral.Format(type, value);
            object? read = Ok(type, text);
            object expected = type.Kind switch
            {
                IecTypeKind.Bool => value.I != 0,
                IecTypeKind.Real => value.D,
                _ => value.I,
            };
            Assert.True(expected.Equals(read), $"{type} {text}: {read} instead of {expected}");
        }
    }
}
