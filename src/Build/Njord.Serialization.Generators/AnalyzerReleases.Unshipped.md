; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
NJS001 | Njord.Serialization | Error | Bus message must be a partial top-level type
NJS002 | Njord.Serialization | Error | Bus message member is not serializable
NJS003 | Njord.Serialization | Error | Bus message type identifier must be greater than zero
NJS004 | Njord.Serialization | Error | Bus message type identifier is used twice
NJS005 | Njord.Serialization | Error | Bus converter must implement IBusConverter<T> once
