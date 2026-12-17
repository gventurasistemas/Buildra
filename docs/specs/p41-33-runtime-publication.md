# P41.33 — tuning do runtime e publicação .NET

## Matriz medida

Release, SDK 10.0.405, Windows 11 x64, cinco execuções do comando offline
`version`. O tamanho é a soma dos arquivos publicados; p95 com cinco amostras é
o maior valor observado.

| variante | publicação | tamanho | mediana startup | p95 startup | observação |
|---|---|---:|---:|---:|---|
| FDD | win-x64, framework-dependent | 50.455.954 B | 651,1 ms | 1.012,3 ms | runtime .NET 10 instalado |
| ReadyToRun | win-x64, framework-dependent | 61.206.674 B | 561,9 ms | 619,0 ms | restore R2R explícito |
| Single-file | win-x64, self-contained | 123.959.270 B | 612,3 ms | 707,4 ms | inclui runtime nativo |
| FDD Linux | linux-x64, framework-dependent em `mcr.microsoft.com/dotnet/runtime:10.0` | imagem externa | 575,8 ms | 586,0 ms | cinco `docker run`, inclui overhead do container |

`version` retornou 0 em todas as variantes. A publicação trimmed
(`PublishTrimmed=true`, `TrimMode=partial`) também retornou 0 em `version` e
`compile` sobre `examples/sales`; não foi escolhida como padrão porque o host
carrega adapters/plugins opcionais e usa reflexão em contratos de extensão.

## Decisão

O fallback suportado é FDD (menor artefato e dependência explícita do runtime).
ReadyToRun é o perfil recomendado para instalações controladas quando startup
é prioritário; single-file é uma opção de distribuição isolada, com custo de
tamanho. Não foi aplicada mudança global de GC/heap: nenhuma medição demonstrou
benefício líquido, e o comportamento padrão do .NET preserva compatibilidade
com adapters e extensões. AOT/trimming agressivo permanece NO-GO até existir
matriz de plugins carregados dinamicamente e testes Linux nativos; a evidência
trimmed parcial acima não é alegação de compatibilidade completa.

Artefatos e comandos reproduzíveis estão em `target/performance/p41-33/` (árvore
ignorada). O gate Release da solução continua obrigatório após qualquer escolha
de publicação.
