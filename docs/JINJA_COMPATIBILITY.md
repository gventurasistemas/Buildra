# Matriz de compatibilidade e desempenho Jinja — P28.15

Atualizado em 13/12/2026. Este relatório separa evidência diferencial realmente executada de testes nativos e não afirma paridade fora das linhas executadas.

## Referências executáveis

| Referência | Identificação | Uso | Limite |
|---|---|---|---|
| dbt OSS | 2.0.11, commit `32b858a762d6d41c4b254f837fc926587a14c8a2` | fixtures SQL já registradas em `docs/REFERENCE_ENVIRONMENT.md` | A CLI não expõe importação de arquivos de projeto como template Jinja. |
| MiniJinja CLI upstream | `minijinja-cli 2.5.0`, SHA-256 `8B09388B88537909D9D1AD903FCD020D4A4E06A9C5E254D128DE6ACFFE6199EA` | saída e classe de falha do núcleo genérico | É upstream compilado em ambiente de teste; a cópia vendorizada no dbt também declara 2.5.0, mas seu CLI está fora do workspace e não foi alterada/compilada. |

O binário de referência foi instalado fora do produto em `reference-environments/minijinja-cli-2.5.0` após a autorização P28.02-HF01. Nem Rust, nem Cargo, nem o executável integram o runtime do DataBuildra.

## Cenários diferenciais MiniJinja

Executados por `MiniJinjaDifferentialTests` com `DATABUILDRA_MINIJINJA_REFERENCE_EXECUTABLE` apontando para o binário acima.

| Capacidade | Cenário | Resultado |
|---|---|---|
| Saída e whitespace | texto literal | Igual: aprovado |
| Tipos numéricos | `{{ 1 + 2 }}` | Igual: `3` |
| Escopo de loop | `for` sobre texto | Igual: `12` |
| Macros/defaults | macro `greet` | Igual: `Hello Ada!` |
| Filtros | `trim`, `lower`, `upper` | Igual: `HELLO` |
| Erro | nome indefinido em modo strict | Ambos rejeitam; a comparação normaliza para classe de falha, pois o texto de diagnóstico é específico do motor |

O CLI upstream imprime booleanos como `true`, enquanto a fixture dbt OSS 2.0.11 já validada imprime `True`. Essa divergência é entre referências; DataBuildra preserva o formato observado no dbt (`True`) e não declara igualdade de apresentação booleana com o CLI upstream. Imports/herança permanecem cobertos nativamente em P28.13, pois a CLI dbt não os expõe como templates de projeto e não há alegação diferencial para eles.

## Benchmarks reproduzíveis

Comando executado:

```powershell
dotnet run --project benchmarks/DataBuildra.Jinja.Benchmarks/DataBuildra.Jinja.Benchmarks.csproj --configuration Release -- --job short --filter *
```

Ambiente: Windows 11 `10.0.26300.10251`, .NET SDK `10.0.401`, runtime `.NET 10.0.12`, x64 RyuJIT AVX2, GC workstation concorrente, BenchmarkDotNet `0.14.0`, ShortRun (1 launch, 3 warmups, 3 iterações). Template: macro, filtro `upper` e loop sobre três caracteres. Resultados medidos, não metas:

| Operação | Média | Alocado/operação |
|---|---:|---:|
| Parse | 1.957 µs | 7.39 KB |
| Compile | 486.2 ns | 2.00 KB |
| Render frio (parse+compile+VM) | 9.244 µs | 27.84 KB |
| Render com bytecode reutilizado | 6.250 µs | 18.48 KB |

Os artefatos CSV, Markdown e HTML de BenchmarkDotNet permanecem em `BenchmarkDotNet.Artifacts/results/`. O ShortRun é uma linha de base reproduzível, não uma alegação de benchmark estatístico de produção.
