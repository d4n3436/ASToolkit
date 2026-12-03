using ASToolkit.Analysis.Scripting;
using ASToolkit.Formats;

namespace ASToolkit.Bot;

internal readonly record struct LevelSetup(string MapPath, MapResourceBuilder File, LevelScriptSummary Script);
