namespace DashSpec.Compiler.Contract;

/// <summary>Типизированная ошибка дома — один язык от компиляции до рендера и API.
/// Code — стабильный машиночитаемый id ('compile.parse', 'render.unsupported-family', 'render.exception');
/// Message — текст читателю (то, что карточка показывает при деградации);
/// Subject — о чём ошибка (card id, slot ref, entry id);
/// Origin — тип исключения-источника, когда ошибка поймана из catch.</summary>
public sealed record DashSpecError(
    string Code,
    string Message,
    DashSpecDiagnosticSeverity Severity = DashSpecDiagnosticSeverity.Error,
    string? Subject = null,
    string? Origin = null);
