// Copyright (c) qlcheck contributors.
namespace Qlcheck.Languages.CSharp;

// The .NET line a target framework belongs to. netcoreapp and net5.0 and later are one line, NetCore.
internal enum FrameworkFamily
{
    NetCore,
    NetStandard,
    NetFramework,
}
