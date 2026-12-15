using PaymentEngine.Domain;
using PaymentEngine.Engine;

namespace PaymentEngine.Tests;

public sealed class EventJsonParserTests
{
    [Fact]
    [Trait("TestId", "PRS-01")]
    public void Parse_ValidEvent_ReturnsRequest()
    {
        const string json = """
            {"EventId":"EVT-1","StartDate":"2025-01-10","EndDate":"2025-02-14",
             "Data":{"SupportLevel":"L3","Count":3,"Ratio":1.5,"Flag":true,"Off":false}}
            """;

        var result = EventJsonParser.Parse(json);

        Assert.True(result.IsSuccess);
        var request = result.Value;
        Assert.Equal("EVT-1", request.EventId);
        Assert.Equal(new DateOnly(2025, 1, 10), request.StartDate);
        Assert.Equal(new DateOnly(2025, 2, 14), request.EndDate);
        Assert.Equal("L3", request.Data.Values["SupportLevel"]);
        Assert.Equal("3", request.Data.Values["Count"]);
        Assert.Equal("1.5", request.Data.Values["Ratio"]);
        Assert.Equal("true", request.Data.Values["Flag"]);
        Assert.Equal("false", request.Data.Values["Off"]);
    }

    [Theory]
    [Trait("TestId", "PRS-02")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("not json")]
    [InlineData("{\"EventId\":\"E\",}")]
    public void Parse_InvalidJson_ReturnsInvalidJson(string json)
    {
        var result = EventJsonParser.Parse(json);

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.InvalidJson && e.Category == ErrorCategory.Validation);
    }

    [Theory]
    [Trait("TestId", "PRS-03")]
    [InlineData("{\"EventId\":\"E\",\"StartDate\":\"2025-01-01\",\"Data\":{}}")]
    [InlineData("{\"EventId\":\"E\",\"StartDate\":\"2025-01-01\",\"EndDate\":null,\"Data\":{}}")]
    public void Parse_MissingEndDate_ReturnsMissingField(string json)
    {
        var result = EventJsonParser.Parse(json);

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.MissingField && e.Message.Contains("EndDate"));
    }

    [Theory]
    [Trait("TestId", "PRS-04")]
    [InlineData("31/01/2025")]
    [InlineData("2025-1-5")]
    [InlineData("2025-02-30")]
    [InlineData("20250131")]
    public void Parse_NonIsoDate_ReturnsInvalidDate(string date)
    {
        var json = $"{{\"EventId\":\"E\",\"StartDate\":\"{date}\",\"EndDate\":\"2025-03-01\",\"Data\":{{}}}}";

        var result = EventJsonParser.Parse(json);

        Assert.True(result.IsFailure);
        Assert.Contains(result.Errors, e => e.Code == ErrorCode.InvalidDate && e.Message.Contains("StartDate"));
    }

    [Fact(Skip = "TODO: P1 - Data absent, null or not an object")]
    [Trait("TestId", "PRS-05")]
    public void Parse_MissingDataObject_ReturnsMissingField() { }

    [Fact(Skip = "TODO: P1 - unknown top-level and Data fields do not fail")]
    [Trait("TestId", "PRS-06")]
    public void Parse_UnknownExtraFields_AreIgnored() { }

    [Fact(Skip = "TODO: P1 - wrong-typed Data values, e.g. SupportLevel 3 vs \"3\"")]
    [Trait("TestId", "PRS-07")]
    public void Parse_NumericAndBooleanDataValues_StoredAsInvariantStrings() { }

    [Fact(Skip = "TODO: P2 - property names are case-sensitive")]
    [Trait("TestId", "PRS-08")]
    public void Parse_LowercasePropertyNames_ReturnsMissingField() { }

    [Fact(Skip = "TODO: P2 - null value in Data is dropped")]
    [Trait("TestId", "PRS-09")]
    public void Parse_NullDataValue_TreatedAsAbsentKey() { }

    [Fact(Skip = "TODO: P2 - array or scalar root")]
    [Trait("TestId", "PRS-10")]
    public void Parse_NonObjectRoot_ReturnsInvalidJson() { }
}
