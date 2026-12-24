using GelyxLabs.Application.Features.GelyxAi;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class WhatsAppTextTests
{
    [Fact]
    public void ToPlainText_RemovesBoldItalicCodeAndLinks()
    {
        var input = "Hola **Ana**!\n- *Reunión* en [link](https://example.com)\nUsa `código` y ~~texto~~";
        var result = WhatsAppText.ToPlainText(input);

        Assert.Equal("Hola Ana!\nReunión en link\nUsa código y texto", result);
    }

    [Fact]
    public void ToPlainText_KeepsCodeBlockContent()
    {
        var input = "```json\n{\"a\":1}\n```\nDespués";
        var result = WhatsAppText.ToPlainText(input);

        Assert.Contains("{\"a\":1}", result);
        Assert.DoesNotContain("```", result);
        Assert.Contains("Después", result);
    }

    [Fact]
    public void ToPlainText_ReturnsEmptyForNullOrEmpty()
    {
        Assert.Equal(string.Empty, WhatsAppText.ToPlainText(null));
        Assert.Equal(string.Empty, WhatsAppText.ToPlainText("   "));
    }
}
