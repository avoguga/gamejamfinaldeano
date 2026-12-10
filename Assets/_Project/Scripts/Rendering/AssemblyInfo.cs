// Metadados do assembly LevantaBoi.Rendering. Nao contem codigo de jogo.
// Existe para o asmdef ter um arquivo (evita o aviso "no scripts associated")
// e para liberar os internals aos testes.
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("LevantaBoi.Tests.EditMode")]
[assembly: InternalsVisibleTo("LevantaBoi.Tests.PlayMode")]
[assembly: InternalsVisibleTo("LevantaBoi.Editor")]
