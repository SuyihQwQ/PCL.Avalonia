// SPDX-License-Identifier: Apache-2.0
using System.Collections.Generic; using Xunit;
namespace PCL.Tests;

/// <summary>光影 Mod 渲染管线冲突应能被崩溃分析识别。</summary>
public class CrashReasonIrisTests {
    private const string Crash = """
---- Minecraft Crash Report ----
Description: Initializing game
java.lang.ExceptionInInitializerError
Caused by: java.lang.IllegalArgumentException: Cannot assign shadow shader SHADOW_TRANSLUCENT to main pipeline shouldersurfing:pipeline/glint_translucent
	at knot//net.irisshaders.iris.pipeline.IrisPipelines.assignPipeline(IrisPipelines.java:347)
	at knot//com.github.exopandora.shouldersurfing.compat.iris.IrisCompat.assignPipelines(IrisCompat.java:15)
""";

    [Fact]
    public void Iris_pipeline_conflict_is_detected() {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "crash-" + System.Guid.NewGuid().ToString("N") + ".txt");
        System.IO.File.WriteAllText(path, Crash);
        try {
            var analyzer = new global::PCL.CrashAnalyzer();
            analyzer.Import(path);
            analyzer.Prepare();
            analyzer.Analyze();
            Assert.Contains("光影与Mod的渲染管线冲突", analyzer.CrashReasonNamesForTests);
            Assert.Contains(analyzer.CrashReasonDetailsForTests, d => d.Contains("shouldersurfing"));
        } finally {
            System.IO.File.Delete(path);
        }
    }
}
