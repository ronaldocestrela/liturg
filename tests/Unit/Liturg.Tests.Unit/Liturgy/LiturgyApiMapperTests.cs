using System.Text.Json;
using Liturg.Modules.Liturgy.Infrastructure;
using Liturg.Modules.Liturgy.Application;

namespace Liturg.Tests.Unit.Liturgy;

public sealed class LiturgyApiMapperTests
{
  [Fact]
  public void Mapeia_primeiro_item_de_cada_lista_como_no_prototipo()
  {
    const string json = """
      {
        "liturgia": "Festa",
        "cor": "verde",
        "oracoes": { "coleta": "C", "oferendas": "O", "comunhao": "A" },
        "antifonas": { "entrada": "E", "comunhao": "AC" },
        "leituras": {
          "primeiraLeitura": [{ "referencia": "R1", "titulo": "T1", "texto": "Texto 1" }],
          "salmo": [{ "referencia": "S1", "refrao": "Ref", "texto": "Salmo" }],
          "segundaLeitura": [{ "referencia": "R2", "titulo": "T2", "texto": "Texto 2" }],
          "evangelho": [{ "referencia": "Ev", "titulo": "TEv", "texto": "Evangelho" }]
        }
      }
      """;

    var dto = JsonSerializer.Deserialize<LiturgyApiResponseDto>(json)!;
    var payload = LiturgyApiMapper.ToPayload(dto);

    Assert.Equal("Festa", payload.CelebrationTitle);
    Assert.Equal("Texto 1", payload.FirstReading!.Text);
    Assert.Equal("Salmo", payload.Psalm!.Text);
    Assert.Equal("Texto 2", payload.SecondReading!.Text);
    Assert.Equal("Evangelho", payload.Gospel!.Text);
    Assert.Equal("E", payload.Prayers!.EntranceAntiphon);
    Assert.Equal("AC", payload.Prayers.CommunionAntiphon);
    Assert.Equal("A", payload.Prayers.AfterCommunion);
  }
}