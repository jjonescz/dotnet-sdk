// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable
using Microsoft.DotNet.Configurer;

namespace Microsoft.NET.Build.Tests
{
    [TestClass]
    public class GivenThatWeWantToUseAnalyzers : SdkTest
    {

        [TestMethod]
        [DataRow("WebApp", false)]
        [DataRow("WebApp", true)]
        [DataRow("WebApp", null)]
        public void It_resolves_requestdelegategenerator_correctly(string testAssetName, bool? isEnabled)
        {
            var asset = TestAssetsManager
                .CopyTestAsset(testAssetName, identifier: isEnabled.ToString())
                .WithSource()
                .WithProjectChanges(project =>
                {
                    if (isEnabled != null)
                    {
                        var ns = project.Root.Name.Namespace;
                        project.Root.Add(new XElement(ns + "PropertyGroup", new XElement("EnableRequestDelegateGenerator", isEnabled)));
                    }
                });

            VerifyRequestDelegateGeneratorIsUsed(asset, isEnabled);
            VerifyInterceptorsFeatureProperties(asset, isEnabled, "Microsoft.AspNetCore.Http.Generated");
        }

        [TestMethod]
        [DataRow("WebApp", false)]
        [DataRow("WebApp", true)]
        [DataRow("WebApp", null)]
        public void It_resolves_configbindinggenerator_correctly(string testAssetName, bool? isEnabled)
        {
            var asset = TestAssetsManager
                .CopyTestAsset(testAssetName, identifier: isEnabled.ToString())
                .WithSource()
                .WithProjectChanges(project =>
                {
                    if (isEnabled != null)
                    {
                        var ns = project.Root.Name.Namespace;
                        project.Root.Add(new XElement(ns + "PropertyGroup", new XElement("EnableConfigurationBindingGenerator", isEnabled)));
                    }
                });

            VerifyConfigBindingGeneratorIsUsed(asset, isEnabled);
            VerifyInterceptorsFeatureProperties(asset, isEnabled, "Microsoft.Extensions.Configuration.Binder.SourceGeneration");
        }

        [TestMethod]
        public void It_enables_requestdelegategenerator_and_configbindinggenerator_for_PublishAot()
        {
            var asset = TestAssetsManager
                .CopyTestAsset("WebApp")
                .WithSource()
                .WithProjectChanges(project =>
                {
                    var ns = project.Root.Name.Namespace;
                    project.Root.Add(new XElement(ns + "PropertyGroup", new XElement("PublishAot", "true")));
                });

            VerifyRequestDelegateGeneratorIsUsed(asset, expectEnabled: true);
            VerifyConfigBindingGeneratorIsUsed(asset, expectEnabled: true);
            VerifyInterceptorsFeatureProperties(asset, expectEnabled: true, "Microsoft.AspNetCore.Http.Generated", "Microsoft.Extensions.Configuration.Binder.SourceGeneration");
        }

        [TestMethod]
        [DataRow("net10.0", true)]
        [DataRow("net9.0", false)]
        [DataRow("net8.0", false)]
        public void It_enables_validationsgenerator_correctly_for_TargetFramework(string targetFramework, bool expectEnabled)
        {
            var asset = TestAssetsManager
                .CopyTestAsset("WebApp")
                .WithSource()
                .WithTargetFramework(targetFramework);

            VerifyValidationsGeneratorIsUsed(asset, expectEnabled);
            VerifyInterceptorsFeatureProperties(asset, expectEnabled, "Microsoft.Extensions.Validation.Generated");
        }

        [TestMethod]
        public void It_enables_requestdelegategenerator_and_configbindinggenerator_for_PublishTrimmed()
        {
            var asset = TestAssetsManager
                .CopyTestAsset("WebApp")
                .WithSource()
                .WithProjectChanges(project =>
                {
                    var ns = project.Root.Name.Namespace;
                    project.Root.Add(new XElement(ns + "PropertyGroup", new XElement("PublishTrimmed", "true")));
                });

            VerifyRequestDelegateGeneratorIsUsed(asset, expectEnabled: true);
            VerifyConfigBindingGeneratorIsUsed(asset, expectEnabled: true);
            VerifyInterceptorsFeatureProperties(asset, expectEnabled: true, "Microsoft.AspNetCore.Http.Generated", "Microsoft.Extensions.Configuration.Binder.SourceGeneration");
        }

        private void VerifyGeneratorIsUsed(TestAsset asset, bool? expectEnabled, string generatorName)
        {
            var command = new GetValuesCommand(
                Log,
                asset.Path,
                targetFramework: null,
                "Analyzer",
                GetValuesCommand.ValueType.Item);

            command
                .WithWorkingDirectory(asset.Path)
                .Execute()
                .Should().Pass();

            var analyzers = command.GetValues();

            Assert.AreEqual(expectEnabled ?? false, analyzers.Any(analyzer => analyzer.Contains(generatorName)));
        }

        private void VerifyRequestDelegateGeneratorIsUsed(TestAsset asset, bool? expectEnabled)
            => VerifyGeneratorIsUsed(asset, expectEnabled, "Microsoft.AspNetCore.Http.RequestDelegateGenerator.dll");

        private void VerifyConfigBindingGeneratorIsUsed(TestAsset asset, bool? expectEnabled)
            => VerifyGeneratorIsUsed(asset, expectEnabled, "Microsoft.Extensions.Configuration.Binder.SourceGeneration.dll");

        private void VerifyValidationsGeneratorIsUsed(TestAsset asset, bool? expectEnabled)
            => VerifyGeneratorIsUsed(asset, expectEnabled, "Microsoft.Extensions.Validation.ValidationsGenerator.dll");

        private void VerifyInterceptorsFeatureProperties(TestAsset asset, bool? expectEnabled, params string[] expectedNamespaces)
        {
            var command = new GetValuesCommand(
                Log,
                asset.Path,
                targetFramework: null,
                "InterceptorsPreviewNamespaces",
                GetValuesCommand.ValueType.Property);

            command
                .WithWorkingDirectory(asset.Path)
                .Execute()
                .Should().Pass();

            var namespaces = command.GetValues();

            Assert.AreEqual(expectEnabled ?? false, expectedNamespaces.All(expectedNamespace => namespaces.Contains(expectedNamespace)));
        }

        [TestMethod]
        public void It_enables_aspnet_generators_for_non_web_projects_with_framework_reference()
        {
            var testProject = new TestProject()
            {
                Name = "NonWebAppWithAspNet",
                TargetFrameworks = ToolsetInfo.CurrentTargetFramework,
                IsSdkProject = true,
                IsExe = true,
            };

            testProject.AdditionalProperties["ImplicitUsings"] = "Enable";

            testProject.ProjectChanges.Add(project =>
                 {
                     var ns = project.Root.Name.Namespace;

                     // Add FrameworkReference to ASP.NET Core (this is key to reproducing the issue)
                     project.Root.Add(new XElement(ns + "ItemGroup",
                         new XElement(ns + "FrameworkReference", new XAttribute("Include", "Microsoft.AspNetCore.App"))));

                     // Enable configuration binding generator explicitly (like the repro in the issue)
                     project.Root.Add(new XElement(ns + "PropertyGroup",
                         new XElement(ns + "EnableConfigurationBindingGenerator", "true")));
                 });

            testProject.SourceFiles["Program.cs"] = """
                using Microsoft.Extensions.Configuration;

                var c = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string,string?>()
                    {
                        ["Value"] = "42",
                    })
                    .Build();
                C value = new();
                c.Bind(value);

                class C { public int Value { get; set; } }
                """;

            // Create a simple non-web project with ASP.NET FrameworkReference
            var asset = TestAssetsManager
                .CreateTestProject(testProject);

            new BuildCommand(asset)
                .Execute()
                .Should().Pass();

            // Get the actual values to see what's happening
            var command = new GetValuesCommand(
                Log,
                Path.Combine(asset.Path, "NonWebAppWithAspNet"),
                ToolsetInfo.CurrentTargetFramework,
                "InterceptorsPreviewNamespaces",
                GetValuesCommand.ValueType.Property);

            command
                .WithWorkingDirectory(asset.Path)
                .Execute()
                .Should().Pass();

            var namespaces = command.GetValues();

            // This should work correctly - the non-web project should get the InterceptorsPreviewNamespaces
            // because the logic was moved from Web SDK to FrameworkReferenceResolution targets
            Assert.Contains("Microsoft.Extensions.Configuration.Binder.SourceGeneration", namespaces,
                $"Expected InterceptorsPreviewNamespaces to contain 'Microsoft.Extensions.Configuration.Binder.SourceGeneration' but got: [{string.Join(", ", namespaces)}]");
        }

        [TestMethod]
        [DataRow("C#", "AppWithLibrary")]
        [DataRow("VB", "AppWithLibraryVB")]
        [DataRow("F#", "AppWithLibraryFS")]
        public void It_resolves_analyzers_correctly(string language, string testAssetName)
        {
            var asset = TestAssetsManager
                .CopyTestAsset(testAssetName, identifier: language)
                .WithSource()
                .WithProjectChanges(project =>
                {
                    var ns = project.Root.Name.Namespace;
                    project.Root.Add(
                        new XElement(ns + "ItemGroup",
                            new XElement(ns + "PackageReference",
                                new XAttribute("Include", "Microsoft.DependencyValidation.Analyzers"),
                                new XAttribute("Version", "0.9.0")),
                            new XElement(ns + "PackageReference",
                                new XAttribute("Include", "Microsoft.CodeQuality.Analyzers"),
                                new XAttribute("Version", "2.6.0"))));
                });

            var command = new GetValuesCommand(
                Log,
                Path.Combine(asset.Path, "TestApp"),
                ToolsetInfo.CurrentTargetFramework,
                "Analyzer",
                GetValuesCommand.ValueType.Item);

            command
                .WithWorkingDirectory(asset.Path)
                .Execute()
                .Should().Pass();

            var analyzers = command.GetValues();

            switch (language)
            {
                case "C#":
                    analyzers.Select(x => GetPackageAndPath(x)).Should().BeEquivalentTo(new[]
                            {
                                ("microsoft.net.sdk", (string) null, "analyzers/Microsoft.CodeAnalysis.CSharp.NetAnalyzers.dll"),
                                ("microsoft.net.sdk", (string)null, "analyzers/Microsoft.CodeAnalysis.NetAnalyzers.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/System.Text.Json.SourceGeneration.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll"),
                                ("microsoft.codequality.analyzers", "2.6.0", "analyzers/dotnet/cs/Microsoft.CodeQuality.Analyzers.dll"),
                                ("microsoft.codequality.analyzers", "2.6.0", "analyzers/dotnet/cs/Microsoft.CodeQuality.CSharp.Analyzers.dll"),
                                ("microsoft.dependencyvalidation.analyzers", "0.9.0", "analyzers/dotnet/Microsoft.DependencyValidation.Analyzers.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/Microsoft.Extensions.Logging.Generators.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/Microsoft.Extensions.Options.SourceGeneration.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/Microsoft.Interop.LibraryImportGenerator.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/Microsoft.Interop.JavaScript.JSImportGenerator.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/Microsoft.Interop.SourceGeneration.dll"),
                                ("microsoft.netcore.app.ref", (string)null, "analyzers/dotnet/cs/Microsoft.Interop.ComInterfaceGenerator.dll")
                            }
                        );
                    break;

                case "VB":
                    analyzers.Select(x => GetPackageAndPath(x)).Should().BeEquivalentTo(new[]
                            {
                                ("microsoft.net.sdk", (string)null, "analyzers/Microsoft.CodeAnalysis.VisualBasic.NetAnalyzers.dll"),
                                ("microsoft.net.sdk", (string)null, "analyzers/Microsoft.CodeAnalysis.NetAnalyzers.dll"),
                                ("microsoft.codequality.analyzers", "2.6.0", "analyzers/dotnet/vb/Microsoft.CodeQuality.Analyzers.dll"),
                                ("microsoft.codequality.analyzers", "2.6.0", "analyzers/dotnet/vb/Microsoft.CodeQuality.VisualBasic.Analyzers.dll"),
                                ("microsoft.dependencyvalidation.analyzers", "0.9.0", "analyzers/dotnet/Microsoft.DependencyValidation.Analyzers.dll")
                            }
                        );
                    break;

                case "F#":
                    analyzers.Should().BeEmpty();
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(language));
            }
        }

        [TestMethod]
        public void It_resolves_multitargeted_analyzers()
        {
            var testProject = new TestProject()
            {
                TargetFrameworks = $"{ToolsetInfo.CurrentTargetFramework};net472"
            };

            //  Disable analyzers built in to the SDK so we can more easily test the ones coming from NuGet packages
            testProject.AdditionalProperties["EnableNETAnalyzers"] = "false";

            testProject.ProjectChanges.Add(project =>
            {
                var ns = project.Root.Name.Namespace;

                var itemGroup = XElement.Parse($@"
  <ItemGroup>
    <PackageReference Include=""System.Text.Json"" Version=""4.7.0"" Condition="" '$(TargetFramework)' == 'net472' "" />
    <PackageReference Include=""System.Text.Json"" Version=""6.0.0-preview.4.21253.7"" Condition="" '$(TargetFramework)' == '{ToolsetInfo.CurrentTargetFramework}' "" />
  </ItemGroup>");

                project.Root.Add(itemGroup);
            });

            var testAsset = TestAssetsManager.CreateTestProject(testProject);

            List<(string package, string version, string path)> GetAnalyzersForTargetFramework(string targetFramework)
            {
                var getValuesCommand = new GetValuesCommand(testAsset,
                    valueName: "Analyzer",
                    GetValuesCommand.ValueType.Item,
                    targetFramework)
                {
                    DependsOnTargets = "ResolveLockFileAnalyzers"
                };

                getValuesCommand.Execute("-p:TargetFramework=" + targetFramework).Should().Pass();

                return getValuesCommand.GetValues().Select(x => GetPackageAndPath(x)).ToList();
            }

            GetAnalyzersForTargetFramework(ToolsetInfo.CurrentTargetFramework).Should().BeEquivalentTo(new[] { ("system.text.json", "6.0.0-preview.4.21253.7", "analyzers/dotnet/cs/System.Text.Json.SourceGeneration.dll") });
            GetAnalyzersForTargetFramework("net472").Should().BeEmpty();
        }

        [TestMethod]
        [DataRow(false, null)]
        [DataRow(true, null)]
        [DataRow(true, false)]
        public void It_generates_relative_paths_in_analyzer_config_by_default(bool razor, bool? useRelativePaths)
        {
            var testProject = new TestProject
            {
                Name = "AnalyzerConfigPaths",
                ProjectSdk = razor ? "Microsoft.NET.Sdk.Razor" : "Microsoft.NET.Sdk",
                TargetFrameworks = ToolsetInfo.CurrentTargetFramework,
                IsExe = false,
            };

            if (useRelativePaths.HasValue)
            {
                testProject.AdditionalProperties["GenerateMSBuildEditorConfigFileUseRelativePaths"] = useRelativePaths.Value.ToString();
            }

            if (razor)
            {
                testProject.ProjectChanges.Add(project =>
                {
                    var ns = project.Root.Name.Namespace;
                    project.Root.Add(new XElement(ns + "ItemGroup",
                        new XElement(ns + "FrameworkReference", new XAttribute("Include", "Microsoft.AspNetCore.App"))));
                });
                testProject.SourceFiles["Components/Counter.razor"] = "<h1>Counter</h1>";
                testProject.SourceFiles["Class1.cs"] = """
                    public class Class1
                    {
                        public System.Type CounterType => typeof(AnalyzerConfigPaths.Components.Counter);
                    }
                    """;
            }

            var testAsset = TestAssetsManager.CreateTestProject(testProject, identifier: $"{razor}_{useRelativePaths}");

            new BuildCommand(testAsset)
                .Execute()
                .Should().Pass();

            var projectRoot = Path.Combine(testAsset.Path, testProject.Name);
            var generatedConfigPath = Path.Combine(projectRoot, "obj", "Debug", ToolsetInfo.CurrentTargetFramework, $"{testProject.Name}.GeneratedMSBuildEditorConfig.editorconfig");
            File.Exists(generatedConfigPath).Should().BeTrue();
            var configContent = File.ReadAllText(generatedConfigPath);

            if (useRelativePaths != false)
            {
                configContent.Should().NotContainEquivalentOf(projectRoot);
                configContent.Should().NotContainEquivalentOf(projectRoot.Replace('\\', '/'));
                configContent.Should().Contain("config_relative_path.build_property.ProjectDir = ../../../");

                if (razor)
                {
                    configContent.Should().Contain("config_relative_path.build_property.MSBuildProjectDirectory = ../../..");
                    configContent.Should().Contain("[../../../Components/Counter.razor]");
                }
            }
            else
            {
                configContent.Should().Contain($"build_property.ProjectDir = {projectRoot}{Path.DirectorySeparatorChar}");
                configContent.Should().Contain($"build_property.MSBuildProjectDirectory = {projectRoot}");
                configContent.Should().Contain($"[{projectRoot.Replace('\\', '/')}/Components/Counter.razor]");
            }
        }

        static readonly List<string> nugetRoots = new()
            {
                SdkTestContext.Current.NuGetCachePath,
                Path.Combine(CliFolderPathCalculator.DotnetHomePath, ".dotnet", "NuGetFallbackFolder"),
                Path.Combine(SdkTestContext.Current.ToolsetUnderTest.DotNetRoot, "packs")
            };

        static (string package, string version, string path) GetPackageAndPath(string absolutePath)
        {
            absolutePath = Path.GetFullPath(absolutePath);

            if (absolutePath.StartsWith(SdkTestContext.Current.ToolsetUnderTest.SdksPath))
            {
                string path = absolutePath.Substring(SdkTestContext.Current.ToolsetUnderTest.SdksPath.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/');
                var components = path.Split(new char[] { '/' }, 2);
                string sdkName = components[0];
                string pathInSdk = components[1];
                return (sdkName.ToLowerInvariant(), null, pathInSdk);
            }

            foreach (var nugetRoot in nugetRoots)
            {
                if (absolutePath.StartsWith(nugetRoot + Path.DirectorySeparatorChar))
                {
                    string path = absolutePath.Substring(nugetRoot.Length + 1)
                        .Replace(Path.DirectorySeparatorChar, '/');
                    var components = path.Split(new char[] { '/' }, 3);
                    var packageName = components[0];
                    var packageVersion = components[1];
                    var pathInPackage = components[2];
                    //  Don't check package version for analyzers included in targeting pack, as the version changes during development
                    if (packageName.Equals("microsoft.netcore.app.ref", StringComparison.OrdinalIgnoreCase))
                    {
                        packageVersion = null;
                    }
                    return (packageName.ToLowerInvariant(), packageVersion, pathInPackage);
                }
            }

            throw new InvalidDataException("Expected path to be under a known root: " + absolutePath);
        }
    }
}
