using DataBuildra.Jinja;
using Xunit;

namespace DataBuildra.Jinja.Tests;

public sealed class JinjaBytecodeTests
{
    [Fact]
    public void CompilesDeterministicInstructionsAndSourceMap()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("bytecode.sql", "before {{ 1 + 2 }} after"));
        var first = JinjaBytecodeCompiler.Compile(parsed.Template);
        var second = JinjaBytecodeCompiler.Compile(parsed.Template);

        Assert.True(first.IsValid);
        Assert.Equal(first.Instructions.Select(instruction => instruction.ToString()), second.Instructions.Select(instruction => instruction.ToString()));
        Assert.Contains(first.Instructions, instruction => instruction.OpCode == JinjaOpCode.Add);
        Assert.Equal(first.Instructions.Length, first.SourceMap.Length);
    }

    [Fact]
    public void GeneratesAndValidatesConditionalJumps()
    {
        var parsed = JinjaParser.Parse(new JinjaTemplateSource("if.sql", "{% if enabled %}yes{% else %}no{% endif %}"));
        var bytecode = JinjaBytecodeCompiler.Compile(parsed.Template);

        Assert.True(bytecode.IsValid);
        Assert.Contains(bytecode.Instructions, instruction => instruction.OpCode == JinjaOpCode.JumpIfFalse);
        Assert.Contains(bytecode.Instructions, instruction => instruction.OpCode == JinjaOpCode.Jump);
    }

    [Fact]
    public void RejectsInvalidJumpAndStackUnderflow()
    {
        var invalidJump = new JinjaBytecode([new(JinjaOpCode.Jump, 4)], [], []);
        var underflow = new JinjaBytecode([new(JinjaOpCode.Write)], [], []);

        Assert.False(invalidJump.IsValid);
        Assert.False(underflow.IsValid);
        Assert.NotEmpty(invalidJump.Diagnostics);
        Assert.NotEmpty(underflow.Diagnostics);
    }
}
