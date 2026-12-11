using System.Text.Json;
using Capture.Core;
using Xunit;

public class MarkupDefaultsTests
{
    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement;

    [Fact]
    public void ValidDefaultsRoundTripWithoutUnsetFields()
    {
        var value = MarkupDefaults.Parse(Json("""{"arrow":{"stroke":"#00aa55","strokeWidth":9,"shadow":true},"redact":{"fill":"#000000"},"highlight":{"fill":"transparent"}}"""));
        Assert.Equal(9, value["arrow"].StrokeWidth);
        Assert.Null(value["arrow"].FontSize);
        var json = JsonSerializer.Serialize(value, GuideJson.Options);
        Assert.DoesNotContain("fontSize", json);
        Assert.Equal(value, MarkupDefaults.Parse(Json(json)));
        Assert.Empty(MarkupDefaults.Parse(Json("null")));
    }

    [Theory]
    [InlineData("""{"pen":{"stroke":"#000000"}}""")]
    [InlineData("""{"arrow":{"stroke":"red"}}""")]
    [InlineData("""{"arrow":{"fill":"#12345"}}""")]
    [InlineData("""{"arrow":{"strokeWidth":41}}""")]
    [InlineData("""{"text":{"fontSize":4}}""")]
    [InlineData("""{"blur":{"blurRadius":65}}""")]
    [InlineData("""{"arrow":{"stroke":"#000000","script":"x"}}""")]
    [InlineData("""{"arrow":null}""")]
    [InlineData("""[]""")]
    public void InvalidDefaultsAreRejected(string json) =>
        Assert.Throws<InvalidDataException>(() => MarkupDefaults.Parse(Json(json)));
}
