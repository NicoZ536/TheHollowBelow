using NUnitLite;

namespace HollowBelow.Tests
{
    /// <summary>Console entry point: <c>dotnet run -- [NUnitLite options]</c>, e.g. <c>--where "class =~ Door"</c>.</summary>
    public static class TestMain
    {
        public static int Main(string[] args) => new AutoRun(typeof(TestMain).Assembly).Execute(args);
    }
}
