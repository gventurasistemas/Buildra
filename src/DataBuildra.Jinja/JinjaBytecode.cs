using System.Collections.Immutable;
using System.Globalization;

namespace DataBuildra.Jinja;

public enum JinjaOpCode { EmitText, Include, Import, PushConstant, LoadName, GetMember, StoreName, Pop, CallFilter, CallFunction, CallMacro, CallCaller, CallValue, ExecuteStatement, Add, Subtract, Multiply, Divide, Equal, NotEqual, Negate, Not, Write, JumpIfFalse, JumpIfFalseKeep, JumpIfTrueKeep, Jump, BeginLoop, LoopNext, Halt }
public sealed record JinjaInstruction(JinjaOpCode OpCode, int Operand = -1, string? Name = null, int SecondaryOperand = -1, ImmutableArray<string?> ArgumentNames = default, ImmutableArray<JinjaNode> CallerBody = default, JinjaImportNode? Import = null, ImmutableArray<JinjaNode> StatementBody = default);
public sealed record JinjaBytecode(ImmutableArray<JinjaInstruction> Instructions, ImmutableArray<JinjaValue> Constants, ImmutableArray<JinjaSourceSpan> SourceMap, ImmutableDictionary<string, JinjaMacroNode>? Macros = null, string? TemplateName = null)
{
    public ImmutableArray<JinjaDiagnostic> Diagnostics => JinjaBytecodeVerifier.Verify(this);
    public bool IsValid => Diagnostics.IsEmpty;
}

public static class JinjaBytecodeCompiler
{
    public static JinjaBytecode Compile(JinjaTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template); var macros = template.Nodes.OfType<JinjaMacroNode>().ToImmutableDictionary(macro => macro.Name, StringComparer.Ordinal); return Compile(template.Nodes.Where(node => node is not JinjaMacroNode), macros);
    }
    internal static JinjaBytecode Compile(IEnumerable<JinjaNode> nodes, ImmutableDictionary<string, JinjaMacroNode> macros)
    { var materialized = nodes.ToImmutableArray(); var c = new Compiler(macros); c.Nodes(materialized); c.Emit(JinjaOpCode.Halt, span: materialized.IsEmpty ? new JinjaSourceSpan("<template>", 0, 1, 1) : materialized[^1].Span); return c.Result(); }
    internal sealed class Compiler
    {
        private readonly List<JinjaInstruction> instructions = []; private readonly List<JinjaValue> constants = []; private readonly List<JinjaSourceSpan> spans = []; private readonly ImmutableDictionary<string, JinjaMacroNode> macros;
        public Compiler(ImmutableDictionary<string, JinjaMacroNode> macros) { this.macros = macros; }
        public void Nodes(IEnumerable<JinjaNode> nodes) { foreach (var node in nodes) Node(node); }
        private void Node(JinjaNode node)
        {
            switch (node)
            {
                case JinjaTextNode text: Emit(JinjaOpCode.EmitText, Add(JinjaValue.From(text.Text)), span: text.Span); break;
                case JinjaIncludeNode include: Emit(JinjaOpCode.Include, Add(JinjaValue.From(include.TemplateName)), span: include.Span); break;
                case JinjaImportNode import: instructions.Add(new(JinjaOpCode.Import, Import: import)); spans.Add(import.Span); break;
                case JinjaBlockNode block: Nodes(block.Body); break;
                case JinjaOutputNode output: Expression(output.Expression); Emit(JinjaOpCode.Write, span: output.Span); break;
                case JinjaExpressionStatementNode statement: Expression(statement.Expression); Emit(JinjaOpCode.Pop, span: statement.Span); break;
                case JinjaStatementNode statement: instructions.Add(new(JinjaOpCode.ExecuteStatement, Name: statement.Name, StatementBody: statement.Body)); spans.Add(statement.Span); break;
                case JinjaSetNode set: Expression(set.Value); Emit(JinjaOpCode.StoreName, name: set.Name, span: set.Span); break;
                case JinjaIfNode conditional: If(conditional); break;
                case JinjaForNode loop: For(loop); break;
                case JinjaMacroNode: break;
                case JinjaCallBlockNode callBlock: CallBlock(callBlock); break;
                default: throw new NotSupportedException($"Bytecode compilation for {node.GetType().Name} is not available yet.");
            }
        }
        private void If(JinjaIfNode node)
        {
            var exits = new List<int>(); foreach (var branch in node.Branches) { Expression(branch.Condition); var falseJump = Emit(JinjaOpCode.JumpIfFalse, span: branch.Span); Nodes(branch.Body); exits.Add(Emit(JinjaOpCode.Jump, span: branch.Span)); Patch(falseJump, instructions.Count); }
            Nodes(node.ElseBody); foreach (var exit in exits) Patch(exit, instructions.Count);
        }
        private void For(JinjaForNode node)
        {
            Expression(node.Iterable); Emit(JinjaOpCode.BeginLoop, name: node.Target, span: node.Span);
            var loopNext = Emit(JinjaOpCode.LoopNext, name: node.Target, span: node.Span); Nodes(node.Body); Emit(JinjaOpCode.Jump, loopNext, span: node.Span);
            var otherwise = instructions.Count; Nodes(node.ElseBody); var end = instructions.Count;
            instructions[loopNext] = instructions[loopNext] with { Operand = otherwise, SecondaryOperand = end };
        }
        private void Expression(JinjaExpression expression)
        {
            switch (expression)
            {
                case JinjaLiteralExpression literal: Emit(JinjaOpCode.PushConstant, Add(Literal(literal.Value)), span: literal.Span); break;
                case JinjaNameExpression name: Emit(JinjaOpCode.LoadName, name: name.Name, span: name.Span); break;
                case JinjaMemberExpression member: Expression(member.Target); Emit(JinjaOpCode.GetMember, name: member.Member, span: member.Span); break;
                case JinjaUnaryExpression unary: Expression(unary.Operand); Emit(unary.Operator == "-" ? JinjaOpCode.Negate : JinjaOpCode.Not, span: unary.Span); break;
                case JinjaBinaryExpression binary when binary.Operator == "|": Filter(binary); break;
                case JinjaBinaryExpression binary when binary.Operator is "and" or "or": ShortCircuit(binary); break;
                case JinjaBinaryExpression binary: Expression(binary.Left); Expression(binary.Right); Emit(binary.Operator switch { "+" => JinjaOpCode.Add, "-" => JinjaOpCode.Subtract, "*" => JinjaOpCode.Multiply, "/" => JinjaOpCode.Divide, "==" => JinjaOpCode.Equal, "!=" => JinjaOpCode.NotEqual, _ => throw new NotSupportedException($"Operator {binary.Operator} is not bytecode-supported yet.") }, span: binary.Span); break;
                case JinjaCallExpression call when call.Target is JinjaNameExpression target: Call(call, target); break;
                case JinjaCallExpression call when call.Target is JinjaMemberExpression { Target: JinjaNameExpression ns } member && ns.Name is not ("adapter" or "exceptions"): foreach (var argument in call.Arguments) Expression(argument.Value); Emit(JinjaOpCode.CallMacro, call.Arguments.Length, ns.Name + "." + member.Member, span: call.Span, argumentNames: call.Arguments.Select(argument => argument.Name).ToImmutableArray()); break;
                case JinjaCallExpression call: Expression(call.Target); foreach (var argument in call.Arguments) Expression(argument.Value); Emit(JinjaOpCode.CallValue, call.Arguments.Length, span: call.Span, argumentNames: call.Arguments.Select(argument => argument.Name).ToImmutableArray()); break;
                default: throw new NotSupportedException($"Expression {expression.GetType().Name} is not bytecode-supported yet.");
            }
        }
        private void Filter(JinjaBinaryExpression binary)
        { Expression(binary.Left); if (binary.Right is JinjaNameExpression name) Emit(JinjaOpCode.CallFilter, 0, name.Name, span: binary.Span); else if (binary.Right is JinjaCallExpression call && call.Target is JinjaNameExpression target) { if (call.Arguments.Any(argument => argument.Name is not null)) throw new NotSupportedException("Named filter arguments are not supported."); foreach (var argument in call.Arguments) Expression(argument.Value); Emit(JinjaOpCode.CallFilter, call.Arguments.Length, target.Name, span: binary.Span); } else throw new NotSupportedException("A filter must be a named callable."); }
        private void Call(JinjaCallExpression call, JinjaNameExpression target)
        { foreach (var argument in call.Arguments) Expression(argument.Value); var names = call.Arguments.Select(argument => argument.Name).ToImmutableArray(); var opcode = target.Name == "caller" ? JinjaOpCode.CallCaller : macros.ContainsKey(target.Name) ? JinjaOpCode.CallMacro : JinjaOpCode.CallFunction; Emit(opcode, call.Arguments.Length, target.Name, span: call.Span, argumentNames: names); }
        private void CallBlock(JinjaCallBlockNode block)
        { if (block.Call.Target is not JinjaNameExpression target || !macros.ContainsKey(target.Name)) throw new NotSupportedException("A call block must target a declared macro."); foreach (var argument in block.Call.Arguments) Expression(argument.Value); Emit(JinjaOpCode.CallMacro, block.Call.Arguments.Length, target.Name, span: block.Span, argumentNames: block.Call.Arguments.Select(argument => argument.Name).ToImmutableArray(), callerBody: block.Body); Emit(JinjaOpCode.Write, span: block.Span); }
        private void ShortCircuit(JinjaBinaryExpression binary)
        { Expression(binary.Left); var jump = Emit(binary.Operator == "and" ? JinjaOpCode.JumpIfFalseKeep : JinjaOpCode.JumpIfTrueKeep, span: binary.Span); Emit(JinjaOpCode.Pop, span: binary.Span); Expression(binary.Right); Patch(jump, instructions.Count); }
        private int Add(JinjaValue value) { constants.Add(value); return constants.Count - 1; }
        public int Emit(JinjaOpCode op, int operand = -1, string? name = null, int secondaryOperand = -1, JinjaSourceSpan? span = null, ImmutableArray<string?> argumentNames = default, ImmutableArray<JinjaNode> callerBody = default) { instructions.Add(new(op, operand, name, secondaryOperand, argumentNames, callerBody)); spans.Add(span ?? new JinjaSourceSpan("<template>", 0, 1, 1)); return instructions.Count - 1; }
        private void Patch(int index, int target) => instructions[index] = instructions[index] with { Operand = target };
        public JinjaBytecode Result() => new(instructions.ToImmutableArray(), constants.ToImmutableArray(), spans.ToImmutableArray(), macros);
        internal static JinjaValue Literal(string value) => value switch { "true" => JinjaValue.From(true), "false" => JinjaValue.From(false), "none" => JinjaValue.None, _ when long.TryParse(value, CultureInfo.InvariantCulture, out var integer) => JinjaValue.From(integer), _ when double.TryParse(value, CultureInfo.InvariantCulture, out var floating) => JinjaValue.From(floating), _ => JinjaValue.From(value.Trim('\'', '"')) };
    }
}

public static class JinjaBytecodeVerifier
{
    public static ImmutableArray<JinjaDiagnostic> Verify(JinjaBytecode bytecode)
    {
        var errors = ImmutableArray.CreateBuilder<JinjaDiagnostic>(); var depths = new Dictionary<int, int> { [0] = 0 }; var pending = new Queue<int>(); pending.Enqueue(0);
        while (pending.Count > 0) { var pc = pending.Dequeue(); if (pc == bytecode.Instructions.Length) continue; if (pc < 0 || pc > bytecode.Instructions.Length) { errors.Add(Error("JINJA3001", "Jump target is outside bytecode.", bytecode)); continue; } var instruction = bytecode.Instructions[pc]; var depth = depths[pc] + Delta(instruction); if (depth < 0) { errors.Add(Error("JINJA3002", "Bytecode stack underflow.", bytecode)); continue; } foreach (var next in Next(pc, instruction, bytecode.Instructions.Length)) { if (next < 0 || next > bytecode.Instructions.Length) { errors.Add(Error("JINJA3001", "Jump target is outside bytecode.", bytecode)); continue; } if (!depths.TryGetValue(next, out var known)) { depths[next] = depth; pending.Enqueue(next); } else if (known != depth) errors.Add(Error("JINJA3003", "Inconsistent stack depth at control-flow join.", bytecode)); } }
        return errors.ToImmutable();
    }
    private static IEnumerable<int> Next(int pc, JinjaInstruction instruction, int count) => instruction.OpCode switch { JinjaOpCode.Halt => [], JinjaOpCode.Jump => [instruction.Operand], JinjaOpCode.JumpIfFalse or JinjaOpCode.JumpIfFalseKeep or JinjaOpCode.JumpIfTrueKeep => [pc + 1, instruction.Operand], JinjaOpCode.LoopNext => [pc + 1, instruction.Operand, instruction.SecondaryOperand], _ => [pc + 1] };
    private static int Delta(JinjaInstruction instruction) => instruction.OpCode switch { JinjaOpCode.PushConstant or JinjaOpCode.LoadName => 1, JinjaOpCode.StoreName or JinjaOpCode.Write or JinjaOpCode.JumpIfFalse or JinjaOpCode.BeginLoop or JinjaOpCode.Pop => -1, JinjaOpCode.CallFilter => -instruction.Operand, JinjaOpCode.CallFunction or JinjaOpCode.CallMacro or JinjaOpCode.CallCaller => 1 - instruction.Operand, JinjaOpCode.CallValue => -instruction.Operand, JinjaOpCode.Add or JinjaOpCode.Subtract or JinjaOpCode.Multiply or JinjaOpCode.Divide or JinjaOpCode.Equal or JinjaOpCode.NotEqual => -1, _ => 0 };
    private static JinjaDiagnostic Error(string code, string message, JinjaBytecode bytecode) => new(code, message, JinjaDiagnosticSeverity.Error, bytecode.SourceMap.IsEmpty ? null : bytecode.SourceMap[0]);
}
