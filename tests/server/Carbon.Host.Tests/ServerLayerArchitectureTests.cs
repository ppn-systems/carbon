// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Reflection;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Handlers.Identity;
using Carbon.Hosting;
using Carbon.Hosting.Networking;
using Carbon.Hosting.Security;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class ServerLayerArchitectureTests
{
    [Fact]
    public void ServerAssemblies_MustRespectLayerBoundariesAndNeverReferenceEfOrGraphics()
    {
        Assembly[] serverAssemblies =
        [
            typeof(IWorldSessionGateway).Assembly,
            typeof(AuthoritativeWorld).Assembly,
            typeof(Pbkdf2PasswordHasher).Assembly,
            typeof(SignInHandlers).Assembly,
            typeof(CarbonServer).Assembly,
            typeof(Program).Assembly,
        ];

        foreach (Assembly asm in serverAssemblies)
        {
            string? asmName = asm.GetName().Name;
            asmName.Should().NotBe("Carbon.Server", "server assemblies follow Clean Architecture layer names");

            AssemblyName[] refs = asm.GetReferencedAssemblies();
            foreach (AssemblyName reference in refs)
            {
                string refName = reference.Name ?? string.Empty;
                refName.Should().NotContain("EntityFramework", $"{asmName} must remain Native AOT pure without EF Core");
                refName.Should().NotContain("Carbon.Graphics", $"{asmName} must never reference client graphics");
                refName.Should().NotContain("Carbon.App.", $"{asmName} must never reference the client's app");
                refName.Should().NotContain("Carbon.Desktop", $"{asmName} must never reference desktop runner");
                refName.Should().NotContain("Silk.NET", $"{asmName} must never pull windowing/OpenGL dependencies");
            }
        }
    }

    [Fact]
    public void HandlersAssembly_MustNotDependOnHost()
    {
        Assembly handlersAssembly = typeof(SignInHandlers).Assembly;
        AssemblyName[] refs = handlersAssembly.GetReferencedAssemblies();

        foreach (AssemblyName reference in refs)
        {
            string refName = reference.Name ?? string.Empty;
            refName.Should().NotBe("Carbon.Host", "Carbon.Handlers dispatches through Carbon.Abstractions and Carbon.Application only");
            refName.Should().NotBe("Carbon.Hosting", "Carbon.Handlers dispatches through Carbon.Abstractions and Carbon.Application only");
        }
    }

    [Fact]
    public void ServerAssemblies_ShouldNotUseNalixTypeNamePrefixes()
    {
        Assembly[] serverAssemblies =
        [
            typeof(SessionTransportRegistry).Assembly,
            typeof(Program).Assembly,
            typeof(SignInHandlers).Assembly,
        ];

        foreach (Assembly assembly in serverAssemblies)
        {
            assembly.GetTypes()
                .Where(static t => !t.Name.StartsWith('<'))
                .Select(static t => t.Name)
                .Should().NotContain(name => name.Contains("Nalix", StringComparison.Ordinal),
                    because: $"types in {assembly.GetName().Name} should use simple domain names without Nalix* prefixes");
        }
    }
}
