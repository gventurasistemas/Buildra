# P28.00-HF01 — Baseline recovery

## Autorização e escopo

Em 12/12/2026 foi autorizada uma exceção pontual à suspensão de P35 para recuperar a compilação do baseline. O escopo é limitado ao comportamento real exercitado por `tests/DataBuildra.Tests/AdvancedFeaturesTests.cs`; P35 continua suspenso e não será marcado como concluído.

## Investigação REA e causa raiz

Inspeção estática do workspace e do assembly `DataBuildra.Advanced` compilado mostrou que o projeto está presente na solução e referenciado pelos testes, mas contém apenas `DataBuildra.Advanced.csproj`, sem qualquer arquivo `.cs`. A busca em todos os fontes fora de `bin/` e `obj/` encontrou `ResourceAccess`, `JoinCardinality`, `SemanticModelDefinition` e `ModelContractValidator` somente no próprio teste. Não há diretório `.git` nem fonte recuperável no workspace-pai. Assim, não há implementação anterior para recuperar nem referência de projeto quebrada: a causa raiz é uma implementação P35 removida ou nunca materializada, acompanhada de testes preservados.

## Especificação mínima e invariantes

O hotfix implementará, em `DataBuildra.Advanced`, somente:

- contratos imutáveis e validação de modelos: coluna, contrato obrigatório/opcional, mudança incompatível e versão declarada;
- política pura de `access`/grupos/pacotes e validação de exposição com owner, URL e dependências conhecidas;
- compilação segura de consulta de métrica para um modelo semântico, com parâmetros tipados, quoting pelo adapter e bloqueio explícito de joins que possam criar fan-out;
- planejamento de procedure opt-in, com dependências declaradas e validação estrita de parâmetros tipados;
- execução de extensão fora de processo, somente com executável com hash permitido, diretório de trabalho autorizado, allowlist de ambiente, timeout e limite de saída.

Não serão incluídos versionamento de modelos além do contrato exercitado, importação dbt, CLI, persistência, macros, adapters adicionais, extensões in-process, procedures não tipadas ou qualquer outro item de P35.

## Estratégia TDD e aceite HF01

Os testes existentes são o contrato inicial e não serão removidos, enfraquecidos ou ignorados. Antes da implementação, a compilação da suíte deve falhar pela ausência dos tipos. Depois, devem passar:

1. `dotnet restore DataBuildra.slnx`;
2. `dotnet build DataBuildra.slnx --configuration Release --warnaserror`;
3. `dotnet test DataBuildra.slnx --configuration Release --no-build`;
4. testes específicos `AdvancedFeaturesTests` e a inspeção que confirma que os novos tipos não introduzem dependência de SQL/dbt/Python/Rust em runtime.

Qualquer falha será corrigida no hotfix ou registrada como bloqueio. Com todos os resultados reais aprovados, P28.00 será concluída e a sequência retomará em P28.01.

## Implementação e resultado

Foram criados `ContractsAndGovernance.cs`, `MetricsAndProcedures.cs` e `ExtensionHost.cs` no projeto `DataBuildra.Advanced`, além de `tests/DataBuildra.Tests/GlobalUsings.cs` para importar explicitamente `System.Text.Json`, já exigido pelo teste preservado. Nenhum teste ou assertion existente foi removido, desabilitado ou enfraquecido.

O primeiro ciclo de TDD demonstrou os 12 erros de tipos ausentes. A primeira execução dos testes avançados após a implementação revelou uma interpretação incorreta de `protected`; os dois casos falhos determinaram a regra final: `private` exige pacote e grupo, `protected` exige pacote e `public` é livre. Após a correção, os 15 casos avançados passaram, incluindo contrato, versões, access, exposição, métrica parametrizada, bloqueio de fan-out, procedure com opt-in/tipos e extensão fora de processo com hash, allowlist, timeout e limite de saída.

| Comando | Resultado real |
|---|---|
| `dotnet restore DataBuildra.slnx` | Aprovado; todos os projetos atualizados. |
| `dotnet build DataBuildra.slnx --configuration Release --warnaserror` | Aprovado; 0 avisos e 0 erros. |
| `dotnet test DataBuildra.slnx --configuration Release --no-build` | Aprovado; 149/149. |
| `dotnet test ... --filter FullyQualifiedName~AdvancedFeaturesTests` | Aprovado; 15/15. |
| `powershell -ExecutionPolicy Bypass -File scripts/validate.ps1` | Aprovado; build/test Debug 149/149 e smokes de compile/plan. |

Uma busca adicional não encontrou Python, Rust ou dbt em `DataBuildra.Advanced`. P35 continua suspensa: este hotfix não entrega catálogo completo de versões, integrações de CLI/persistência, demais métricas, extensões in-process ou qualquer item não exercitado pelos testes de baseline.
