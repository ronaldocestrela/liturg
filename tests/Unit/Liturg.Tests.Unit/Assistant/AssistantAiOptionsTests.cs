using Liturg.Modules.Assistant.Application.Options;

namespace Liturg.Tests.Unit.Assistant;

/// <summary>
/// Valida os padrões de configuração do contrato AssistantAiOptions conforme as ADRs 0032 e 0033.
/// </summary>
public sealed class AssistantAiOptionsTests
{
  /// <summary>
  /// Garante que os valores padrão seguem a dimensão vetorial de 1536 (ADR-0033) e nome de seção esperado.
  /// </summary>
  [Fact]
  public void Defaults_match_adr_0033_vector_dimension_and_section_name()
  {
    var options = new AssistantAiOptions();

    Assert.Equal("Assistant:Ai", AssistantAiOptions.SectionName);
    Assert.Equal(1536, options.EmbeddingDimensions);
    Assert.InRange(options.MinimumSimilarityThreshold, 0.0, 1.0);
    Assert.Equal(string.Empty, options.Provider);
    Assert.Equal(string.Empty, options.ChatModel);
    Assert.Equal(string.Empty, options.EmbeddingModel);
  }
}

