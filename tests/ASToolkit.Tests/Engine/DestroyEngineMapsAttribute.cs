using System.Reflection;
using Xunit.v3;

namespace ASToolkit.Tests.Engine;

[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class DestroyEngineMapsAttribute : BeforeAfterTestAttribute
{
    public override void After(MethodInfo methodUnderTest, IXunitTest test) => EngineTestMap.DestroyMaps(test.UniqueID);
}
