using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;

namespace DataBuildra.Jinja;

public sealed record JinjaVmResult(string Output, ImmutableArray<JinjaDiagnostic> Diagnostics, ImmutableDictionary<string, JinjaValue>? Variables = null)
{ public bool Success => Diagnostics.All(diagnostic => diagnostic.Severity != JinjaDiagnosticSeverity.Error); }
public delegate Task JinjaStatementExecutor(string name, ImmutableArray<JinjaNode> body, IReadOnlyDictionary<string, JinjaValue> variables, CancellationToken cancellationToken);

public static class JinjaVirtualMachine
{
    public static Task<JinjaVmResult> ExecuteAsync(JinjaBytecode bytecode, IReadOnlyDictionary<string, JinjaValue>? globals = null, JinjaExecutionLimits? limits = null, JinjaBuiltins? builtins = null, JinjaStatementExecutor? statementExecutor = null, CancellationToken cancellationToken = default)
    {
        var effective = limits ?? new JinjaExecutionLimits();
        return ExecuteAsync(bytecode, globals, effective, builtins, 0, new JinjaExecutionBudget(effective), cancellationToken, statementExecutor);
    }

    public static async Task<JinjaVmResult> RenderAsync(JinjaTemplateSource source, IJinjaTemplateLoader loader, IReadOnlyDictionary<string, JinjaValue>? globals = null, JinjaExecutionLimits? limits = null, JinjaBuiltins? builtins = null, JinjaStatementExecutor? statementExecutor = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(loader);
        var effective = limits ?? new JinjaExecutionLimits();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(effective.MaxExecutionTime);
        try
        {
            return await RenderTemplateAsync(source, loader, globals, effective, builtins, new HashSet<string>(StringComparer.Ordinal), new Dictionary<string, JinjaBlockNode>(StringComparer.Ordinal), new JinjaExecutionBudget(effective), statementExecutor, timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            var code = cancellationToken.IsCancellationRequested ? "JINJA4003" : "JINJA4005";
            var message = cancellationToken.IsCancellationRequested ? "Execution cancelled." : "Execution time limit exceeded.";
            return new JinjaVmResult(string.Empty, [new JinjaDiagnostic(code, message, JinjaDiagnosticSeverity.Error)]);
        }
    }

    private static async Task<JinjaVmResult> RenderTemplateAsync(JinjaTemplateSource source, IJinjaTemplateLoader loader, IReadOnlyDictionary<string, JinjaValue>? globals, JinjaExecutionLimits? limits, JinjaBuiltins? builtins, HashSet<string> loading, Dictionary<string, JinjaBlockNode> overrides, JinjaExecutionBudget budget, JinjaStatementExecutor? statementExecutor, CancellationToken cancellationToken)
    {
        string name;
        try { name = JinjaInMemoryTemplateLoader.Normalize(source.Name, null); }
        catch (JinjaValueException exception) { return new JinjaVmResult(string.Empty, [new JinjaDiagnostic("JINJA4004", exception.Message, JinjaDiagnosticSeverity.Error, null)]); }
        if (loading.Count >= (limits ?? new JinjaExecutionLimits()).MaxTemplateDepth) return new JinjaVmResult(string.Empty, [new JinjaDiagnostic("JINJA4004", "Maximum template composition depth exceeded.", JinjaDiagnosticSeverity.Error, null)]);
        if (!loading.Add(name)) return new JinjaVmResult(string.Empty, [new JinjaDiagnostic("JINJA4004", $"Template dependency cycle detected at '{name}'.", JinjaDiagnosticSeverity.Error, null)]);
        try
        {
            var parsed = JinjaParser.Parse(source, new JinjaEnvironmentOptions(limits: limits));
            if (!parsed.Success) return new JinjaVmResult(string.Empty, parsed.Diagnostics);
            var duplicateBlock = parsed.Template.Nodes.OfType<JinjaBlockNode>().GroupBy(block => block.Name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
            if (duplicateBlock is not null) return new JinjaVmResult(string.Empty, [new JinjaDiagnostic("JINJA2001", $"Duplicate block '{duplicateBlock.Key}'.", JinjaDiagnosticSeverity.Error, duplicateBlock.Last().Span)]);
            var parents = parsed.Template.Nodes.OfType<JinjaExtendsNode>().ToArray();
            if (parents.Length > 1) return new JinjaVmResult(string.Empty, [new JinjaDiagnostic("JINJA2001", "Multiple extends declarations are not allowed.", JinjaDiagnosticSeverity.Error, parents[1].Span)]);
            if (parents.Length == 1)
            {
                foreach (var block in parsed.Template.Nodes.OfType<JinjaBlockNode>()) overrides.TryAdd(block.Name, block);
                var parentName = JinjaInMemoryTemplateLoader.Normalize(parents[0].TemplateName, name);
                var parent = await loader.TryLoadAsync(parentName, cancellationToken);
                if (parent is null || !string.Equals(parent.Name, parentName, StringComparison.Ordinal)) return new JinjaVmResult(string.Empty, [new JinjaDiagnostic("JINJA4004", $"Parent template '{parentName}' was not found or has an invalid identity.", JinjaDiagnosticSeverity.Error, parents[0].Span)]);
                return await RenderTemplateAsync(parent, loader, globals, limits, builtins, loading, overrides, budget, statementExecutor, cancellationToken);
            }
            var nodes = parsed.Template.Nodes.Select(node => node is JinjaBlockNode block && overrides.TryGetValue(block.Name, out var replacement) ? replacement : node).ToImmutableArray();
            var bytecode = JinjaBytecodeCompiler.Compile(new JinjaTemplate(nodes)) with { TemplateName = name };
            return await ExecuteAsync(bytecode, globals, limits, builtins, 0, loader, loading, budget, statementExecutor: statementExecutor, cancellationToken: cancellationToken);
        }
        catch (JinjaValueException exception)
        {
            return new JinjaVmResult(string.Empty, [new JinjaDiagnostic(exception.Code, exception.Message, JinjaDiagnosticSeverity.Error, null)]);
        }
        finally { loading.Remove(name); }
    }

    private static Task<JinjaVmResult> ExecuteAsync(JinjaBytecode bytecode, IReadOnlyDictionary<string, JinjaValue>? globals, JinjaExecutionLimits? limits, JinjaBuiltins? builtins, int callDepth, JinjaExecutionBudget budget, CancellationToken cancellationToken, JinjaStatementExecutor? statementExecutor = null)
        => ExecuteAsync(bytecode, globals, limits, builtins, callDepth, null, new HashSet<string>(StringComparer.Ordinal), budget, cancellationToken: cancellationToken, statementExecutor: statementExecutor);

    private static Task<JinjaVmResult> ExecuteAsync(JinjaBytecode bytecode, IReadOnlyDictionary<string, JinjaValue>? globals, JinjaExecutionLimits? limits, JinjaBuiltins? builtins, int callDepth, IJinjaTemplateLoader? loader, HashSet<string> loading, JinjaExecutionBudget budget, ImportState? importState = null, IReadOnlyDictionary<string, string>? macroResolution = null, JinjaStatementExecutor? statementExecutor = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bytecode); var errors = ImmutableArray.CreateBuilder<JinjaDiagnostic>();
        if (!bytecode.IsValid) return Task.FromResult(new JinjaVmResult(string.Empty, bytecode.Diagnostics));
        var values = new Dictionary<string, JinjaValue>(globals ?? new Dictionary<string, JinjaValue>(), StringComparer.Ordinal); var registry = builtins ?? JinjaBuiltins.Create(); var state = importState ?? new ImportState(bytecode.Macros); state.AddLocalMacros(bytecode.Macros); macroResolution ??= state.GetResolution(bytecode.TemplateName); var macros = state.Macros; var importedNames = state.ImportedNames; var moduleScopes = state.ModuleScopes; var stack = new Stack<JinjaValue>(); var loops = new Stack<LoopFrame>(); var output = new StringBuilder(); var effective = limits ?? new JinjaExecutionLimits(); var pc = 0;
        while (pc < bytecode.Instructions.Length)
        {
            if (cancellationToken.IsCancellationRequested) { errors.Add(Error("JINJA4003", "Execution cancelled.", bytecode, pc)); break; }
            if (!budget.TryConsume(out var budgetError)) { errors.Add(Error(budgetError.Code, budgetError.Message, bytecode, pc)); break; }
            var i = bytecode.Instructions[pc++];
            try
            {
                switch (i.OpCode)
                {
                    case JinjaOpCode.Halt: return Task.FromResult(new JinjaVmResult(output.ToString(), errors.ToImmutable(), values.ToImmutableDictionary(StringComparer.Ordinal)));
                    case JinjaOpCode.EmitText: Append(JinjaValue.ToDisplayString(bytecode.Constants[i.Operand])); break;
                    case JinjaOpCode.Include: Include(bytecode.Constants[i.Operand].Text); break;
                    case JinjaOpCode.Import: Import(i.Import ?? throw new JinjaValueException("Invalid import instruction.")); break;
                    case JinjaOpCode.PushConstant: stack.Push(bytecode.Constants[i.Operand]); break;
                    case JinjaOpCode.LoadName: if (i.Name is null || !values.TryGetValue(i.Name, out var value)) { errors.Add(Error("JINJA4001", $"Undefined name '{i.Name}'.", bytecode, pc - 1)); stack.Push(JinjaValue.Undefined); } else stack.Push(value); break;
                    case JinjaOpCode.GetMember: stack.Push(Member(Pop(), i.Name)); break;
                    case JinjaOpCode.StoreName: values[i.Name ?? throw new InvalidOperationException()] = Pop(); break;
                    case JinjaOpCode.Pop: Pop(); break;
                    case JinjaOpCode.CallFilter: Call(i, registry.InvokeFilter, includeTarget: true); break;
                    case JinjaOpCode.CallFunction:
                        if (i.Name is not null && (macros.ContainsKey(i.Name) || macroResolution.ContainsKey(i.Name))) CallMacro(i);
                        else if (i.Name is not null && values.TryGetValue(i.Name, out var globalCallable) && globalCallable.Kind == JinjaValueKind.Callable) CallGlobalCallable(i, globalCallable);
                        else CallFunction(i);
                        break;
                    case JinjaOpCode.CallMacro: CallMacro(i); break;
                    case JinjaOpCode.CallCaller: if (i.Operand != 0 || !values.TryGetValue("caller", out var caller)) throw new JinjaValueException("caller is only available without arguments inside a call block."); else stack.Push(caller); break;
                    case JinjaOpCode.CallValue: CallValue(i); break;
                    case JinjaOpCode.ExecuteStatement:
                        if (statementExecutor is null) throw new JinjaValueException("Statement execution requires a dbt runtime executor.");
                        statementExecutor(i.Name ?? throw new JinjaValueException("Statement name is required."), i.StatementBody, values.ToImmutableDictionary(StringComparer.Ordinal), cancellationToken).GetAwaiter().GetResult();
                        break;
                    case JinjaOpCode.Write: Append(JinjaValue.ToDisplayString(Pop())); break;
                    case JinjaOpCode.Add: Binary(JinjaValue.Add); break;
                    case JinjaOpCode.Subtract: Numeric((a, b) => a - b); break;
                    case JinjaOpCode.Multiply: Numeric((a, b) => a * b); break;
                    case JinjaOpCode.Divide: Numeric((a, b) => a / b); break;
                    case JinjaOpCode.Equal: Compare(equal: true); break;
                    case JinjaOpCode.NotEqual: Compare(equal: false); break;
                    case JinjaOpCode.Negate: { var v = Pop(); stack.Push(v.Kind == JinjaValueKind.Integral ? JinjaValue.From(-v.Integral) : JinjaValue.From(-v.FloatingPoint)); break; }
                    case JinjaOpCode.Not: stack.Push(JinjaValue.From(!Pop().Truthy)); break;
                    case JinjaOpCode.JumpIfFalse: if (!Pop().Truthy) pc = i.Operand; break;
                    case JinjaOpCode.JumpIfFalseKeep: if (!stack.Peek().Truthy) pc = i.Operand; break;
                    case JinjaOpCode.JumpIfTrueKeep: if (stack.Peek().Truthy) pc = i.Operand; break;
                    case JinjaOpCode.Jump: pc = i.Operand; break;
                    case JinjaOpCode.BeginLoop: loops.Push(new LoopFrame(i.Name ?? throw new InvalidOperationException(), Pop().Enumerate().GetEnumerator(), values)); break;
                    case JinjaOpCode.LoopNext:
                        var frame = loops.Peek();
                        if (frame.Enumerator.MoveNext()) { frame.HadValue = true; values[frame.Name] = frame.Enumerator.Current; }
                        else { loops.Pop(); frame.Restore(values); pc = frame.HadValue ? i.SecondaryOperand : i.Operand; }
                        break;
                }
            }
            catch (Exception exception) when (exception is JinjaValueException or InvalidOperationException or DivideByZeroException) { errors.Add(Error(exception is JinjaValueException jinjaException ? jinjaException.Code : "JINJA4004", exception.Message, bytecode, pc - 1)); break; }
        }
        return Task.FromResult(new JinjaVmResult(output.ToString(), errors.ToImmutable()));
        JinjaValue Pop() => stack.Count == 0 ? throw new InvalidOperationException("VM stack underflow.") : stack.Pop();
        void Append(string text) { if (output.Length + text.Length > effective.MaxOutputCharacters) throw new JinjaValueException("Output size limit exceeded."); output.Append(text); }
        void Binary(Func<JinjaValue, JinjaValue, JinjaValue> operation) { var right = Pop(); stack.Push(operation(Pop(), right)); }
        void Numeric(Func<double, double, double> operation) { var right = Pop(); var left = Pop(); var a = left.Kind == JinjaValueKind.Integral ? left.Integral : left.FloatingPoint; var b = right.Kind == JinjaValueKind.Integral ? right.Integral : right.FloatingPoint; stack.Push(JinjaValue.From(operation(a, b))); }
        void Compare(bool equal) { var right = Pop(); var same = Pop().ValueEquals(right); stack.Push(JinjaValue.From(equal == same)); }
        static JinjaValue Member(JinjaValue value, string? name) => name is null ? throw new JinjaValueException("Invalid member instruction.") : value.Kind switch
        {
            JinjaValueKind.Map when value.Map.TryGetValue(name, out var mapped) => mapped,
            JinjaValueKind.HostObject when value.HostObject.TryGetMember(name, out var hostMember) => hostMember,
            _ => JinjaValue.Undefined
        };
        void Call(JinjaInstruction instruction, Func<string, IReadOnlyList<JinjaValue>, JinjaValue> callable, bool includeTarget) { var args = new List<JinjaValue>(); for (var index = 0; index < instruction.Operand; index++) args.Add(Pop()); args.Reverse(); if (includeTarget) args.Insert(0, Pop()); stack.Push(callable(instruction.Name ?? throw new InvalidOperationException(), args)); }
        void CallFunction(JinjaInstruction instruction) { var args = new List<JinjaValue>(); for (var index = 0; index < instruction.Operand; index++) args.Add(Pop()); args.Reverse(); stack.Push(registry.InvokeFunction(instruction.Name ?? throw new InvalidOperationException(), args, instruction.ArgumentNames.IsDefault ? [] : instruction.ArgumentNames)); }
        void CallGlobalCallable(JinjaInstruction instruction, JinjaValue callable) { var args = new List<JinjaValue>(); for (var index = 0; index < instruction.Operand; index++) args.Add(Pop()); args.Reverse(); stack.Push(callable.Callable.Invoke(args, instruction.ArgumentNames.IsDefault ? [] : instruction.ArgumentNames)); }
        void CallValue(JinjaInstruction instruction) { var args = new List<JinjaValue>(); for (var index = 0; index < instruction.Operand; index++) args.Add(Pop()); args.Reverse(); var callable = Pop(); if (callable.Kind != JinjaValueKind.Callable) throw new JinjaValueException("Jinja value is not callable."); stack.Push(callable.Callable.Invoke(args, instruction.ArgumentNames.IsDefault ? [] : instruction.ArgumentNames)); }
        void CallMacro(JinjaInstruction instruction)
        {
            if (callDepth >= effective.MaxCallDepth) throw new JinjaValueException("Macro recursion limit exceeded.");
            if (instruction.Name is null) throw new JinjaValueException("Invalid macro instruction.");
            var macroName = macroResolution.TryGetValue(instruction.Name, out var resolvedName) ? resolvedName : instruction.Name;
            if (!macros.TryGetValue(macroName, out var macro)) throw new JinjaValueException($"Undefined macro '{instruction.Name}'.");
            var supplied = new JinjaValue[instruction.Operand]; for (var index = supplied.Length - 1; index >= 0; index--) supplied[index] = Pop();
            var local = new Dictionary<string, JinjaValue>(importedNames.ContainsKey(macroName) ? globals ?? new Dictionary<string, JinjaValue>() : values, StringComparer.Ordinal); var bound = new HashSet<string>(StringComparer.Ordinal); var positional = 0; var namedSeen = false;
            if (moduleScopes.TryGetValue(macroName, out var moduleScope)) foreach (var entry in moduleScope) local[entry.Key] = entry.Value;
            if (!instruction.CallerBody.IsDefault)
            {
                var callerBytecode = JinjaBytecodeCompiler.Compile(instruction.CallerBody, macros.ToImmutableDictionary(StringComparer.Ordinal)) with { TemplateName = bytecode.TemplateName };
                var callerResult = ExecuteAsync(callerBytecode, values, effective, registry, callDepth + 1, loader, loading, budget, state, statementExecutor: statementExecutor, cancellationToken: cancellationToken).GetAwaiter().GetResult();
                if (!callerResult.Success) { var error = callerResult.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error); throw new JinjaValueException(error.Message, error.Code); }
                local["caller"] = JinjaValue.From(callerResult.Output);
            }
            for (var index = 0; index < supplied.Length; index++)
            {
                var argumentName = instruction.ArgumentNames.IsDefaultOrEmpty ? null : instruction.ArgumentNames[index];
                if (argumentName is null)
                {
                    if (namedSeen || positional >= macro.Parameters.Length) throw new JinjaValueException($"Invalid positional arguments for macro '{macro.Name}'.");
                    var parameter = macro.Parameters[positional++]; local[parameter.Name] = supplied[index]; bound.Add(parameter.Name);
                }
                else
                {
                    namedSeen = true; var parameter = macro.Parameters.FirstOrDefault(candidate => candidate.Name == argumentName);
                    if (parameter is null) continue;
                    if (!bound.Add(argumentName)) throw new JinjaValueException($"Duplicate named argument '{argumentName}' for macro '{macro.Name}'.");
                    local[argumentName] = supplied[index];
                }
            }
            foreach (var parameter in macro.Parameters.Where(parameter => !bound.Contains(parameter.Name)))
            {
                if (parameter.DefaultValue is JinjaLiteralExpression literal) local[parameter.Name] = JinjaBytecodeCompiler.Compiler.Literal(literal.Value);
                else if (parameter.DefaultValue is JinjaNameExpression name && local.TryGetValue(name.Name, out var value)) local[parameter.Name] = value;
                else local[parameter.Name] = JinjaValue.Undefined;
            }
            var macroOrigin = importedNames.TryGetValue(macroName, out var origin) ? origin : bytecode.TemplateName;
            var macroBytecode = JinjaBytecodeCompiler.Compile(macro.Body, macros.ToImmutableDictionary(StringComparer.Ordinal)) with { TemplateName = macroOrigin };
            JinjaVmResult result;
            try
            {
                result = ExecuteAsync(macroBytecode, local, effective, registry, callDepth + 1, loader, loading, budget, state, state.GetResolution(macroOrigin), statementExecutor, cancellationToken).GetAwaiter().GetResult();
            }
            catch (JinjaReturnException returned)
            {
                stack.Push(returned.Value);
                return;
            }
            if (!result.Success) { var error = result.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error); throw new JinjaValueException(error.Message, error.Code); }
            stack.Push(JinjaValue.From(result.Output));
        }
        void Import(JinjaImportNode import)
        {
            if (loader is null) throw new JinjaValueException("Template import requires a configured loader.");
            var name = JinjaInMemoryTemplateLoader.Normalize(import.TemplateName, bytecode.TemplateName);
            var template = loader.TryLoadAsync(name, cancellationToken).AsTask().GetAwaiter().GetResult();
            if (template is null || !string.Equals(template.Name, name, StringComparison.Ordinal)) throw new JinjaValueException($"Imported template '{name}' was not found or has an invalid identity.");
            if (loading.Contains(name)) throw new JinjaValueException($"Template dependency cycle detected at '{name}'.");
            var parsed = JinjaParser.Parse(template, new JinjaEnvironmentOptions(limits: effective));
            if (!parsed.Success) throw new JinjaValueException(parsed.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error).Message);
            if (parsed.Template.Nodes.Any(node => node is JinjaExtendsNode)) throw new JinjaValueException("Inheritance in imported templates is not supported.");
            if (parsed.Template.Nodes.Any(node => node is not JinjaMacroNode && node is not JinjaSetNode && node is not JinjaImportNode && (node is not JinjaTextNode text || !string.IsNullOrWhiteSpace(text.Text)))) throw new JinjaValueException("Imported template initialization is not supported yet.");
            var initializer = JinjaBytecodeCompiler.Compile(new JinjaTemplate(parsed.Template.Nodes.Where(node => node is JinjaSetNode or JinjaMacroNode or JinjaImportNode).ToImmutableArray())) with { TemplateName = name };
            loading.Add(name);
            JinjaVmResult initialized;
            try
            {
                initialized = ExecuteAsync(initializer, globals, effective, registry, callDepth + 1, loader, loading, budget, state, statementExecutor: statementExecutor, cancellationToken: cancellationToken).GetAwaiter().GetResult();
            }
            finally
            {
                loading.Remove(name);
            }
            if (!initialized.Success || initialized.Variables is null) { var error = initialized.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error); throw new JinjaValueException(error.Message, error.Code); }
            var moduleScope = new Dictionary<string, JinjaValue>(initialized.Variables, StringComparer.Ordinal);
            var available = parsed.Template.Nodes.OfType<JinjaMacroNode>().ToDictionary(macro => macro.Name, StringComparer.Ordinal);
            var localResolution = state.GetOrCreateResolution(bytecode.TemplateName);
            void Expose(string alias, JinjaMacroNode macro)
            {
                var privateAlias = (bytecode.TemplateName ?? "<anonymous>") + "::" + alias;
                macros[privateAlias] = macro;
                importedNames[privateAlias] = name;
                moduleScopes[privateAlias] = moduleScope;
                localResolution[alias] = privateAlias;
            }
            if (import.Namespace is not null) { foreach (var pair in available) Expose(import.Namespace + "." + pair.Key, pair.Value); }
            else foreach (var (original, alias) in import.Names) { if (!available.TryGetValue(original, out var macro)) throw new JinjaValueException($"Macro '{original}' not found in '{name}'."); Expose(alias, macro); }
        }
        void Include(string name)
        {
            if (loader is null) throw new JinjaValueException("Template include requires a configured loader.");
            var normalizedName = JinjaInMemoryTemplateLoader.Normalize(name, bytecode.TemplateName);
            var template = loader.TryLoadAsync(normalizedName, cancellationToken).AsTask().GetAwaiter().GetResult();
            if (template is null) throw new JinjaValueException($"Included template '{name}' was not found.");
            if (!string.Equals(template.Name, normalizedName, StringComparison.Ordinal)) throw new JinjaValueException("Loader returned a template with an unexpected name.");
            var result = RenderTemplateAsync(template, loader, values, effective, registry, loading, new Dictionary<string, JinjaBlockNode>(StringComparer.Ordinal), budget, statementExecutor, cancellationToken).GetAwaiter().GetResult();
            if (!result.Success) { var error = result.Diagnostics.First(diagnostic => diagnostic.Severity == JinjaDiagnosticSeverity.Error); throw new JinjaValueException(error.Message, error.Code); }
            Append(result.Output);
        }
    }
    private sealed class ImportState
    {
        public ImportState(ImmutableDictionary<string, JinjaMacroNode>? macros)
        {
            Macros = new Dictionary<string, JinjaMacroNode>(macros ?? ImmutableDictionary<string, JinjaMacroNode>.Empty, StringComparer.Ordinal);
        }

        public Dictionary<string, JinjaMacroNode> Macros { get; }
        public Dictionary<string, string> ImportedNames { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, JinjaValue>> ModuleScopes { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, string>> ModuleResolutions { get; } = new(StringComparer.Ordinal);
        public IReadOnlyDictionary<string, string> GetResolution(string? templateName) => templateName is null ? EmptyResolution : GetOrCreateResolution(templateName);
        public Dictionary<string, string> GetOrCreateResolution(string? templateName)
        {
            var key = templateName ?? "<anonymous>";
            if (!ModuleResolutions.TryGetValue(key, out var resolution)) ModuleResolutions[key] = resolution = new Dictionary<string, string>(StringComparer.Ordinal);
            return resolution;
        }
        public void AddLocalMacros(ImmutableDictionary<string, JinjaMacroNode>? macros)
        {
            if (macros is null) return;
            foreach (var pair in macros) Macros.TryAdd(pair.Key, pair.Value);
        }
        private static IReadOnlyDictionary<string, string> EmptyResolution { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
    }
    private sealed class JinjaExecutionBudget
    {
        private readonly Stopwatch stopwatch = Stopwatch.StartNew();
        private readonly JinjaExecutionLimits limits;
        private int instructions;

        public JinjaExecutionBudget(JinjaExecutionLimits limits) { this.limits = limits; }

        public bool TryConsume(out (string Code, string Message) error)
        {
            if (stopwatch.Elapsed > limits.MaxExecutionTime)
            {
                error = ("JINJA4005", "Execution time limit exceeded.");
                return false;
            }
            if (++instructions > limits.MaxInstructions)
            {
                error = ("JINJA4002", "Instruction budget exceeded.");
                return false;
            }
            error = default;
            return true;
        }
    }
    private sealed class LoopFrame
    {
        private readonly bool existed; private readonly JinjaValue? prior;
        public LoopFrame(string name, IEnumerator<JinjaValue> enumerator, Dictionary<string, JinjaValue> values)
        { Name = name; Enumerator = enumerator; existed = values.TryGetValue(name, out var previous); prior = previous; }
        public string Name { get; } public IEnumerator<JinjaValue> Enumerator { get; } public bool HadValue { get; set; }
        public void Restore(Dictionary<string, JinjaValue> target) { Enumerator.Dispose(); if (existed) target[Name] = prior!; else target.Remove(Name); }
    }
    private static JinjaDiagnostic Error(string code, string message, JinjaBytecode bytecode, int pc) => new(code, message, JinjaDiagnosticSeverity.Error, bytecode.SourceMap[Math.Clamp(pc, 0, bytecode.SourceMap.Length - 1)]);
}
