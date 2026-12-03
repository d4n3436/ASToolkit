using ASToolkit.Formats;
using ASToolkit.Generation.Pipeline;
using ASToolkit.Generation.Style;

namespace ASToolkit.Tests.Generation;

internal sealed record GeneratedSet(LevelPipeline Pipeline, StyleModel Model, ObjectTable Objects, IReadOnlyDictionary<CaseKey, GeneratedCase> Cases);
