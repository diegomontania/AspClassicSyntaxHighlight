using System.Runtime.CompilerServices;

// O projeto de teste net48 (AspClassic.Vsix.Tests) referencia o Vsix direto para
// cobrir por dentro os helpers e estados internos (AspPairState, AspProjectionClassifier,
// AspSignatureHelpSource.FunctionBeforeParen/ParseArgNames, AspQuickInfoSource.DefinitionLine,
// AspNavigation.WordAt) que antes eram replicados no lado Core so para serem testaveis.
[assembly: InternalsVisibleTo("AspClassic.Vsix.Tests")]
