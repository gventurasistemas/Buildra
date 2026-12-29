# DataBuildra no SQL Server

## Prompts de correção e validação

Referência desta demanda: **dbt Core 1.8.9 + dbt-sqlserver 1.8.7**.

Versão documental 1.0 | 29/12/2026 | Demanda independente das trilhas P41 e de paridade 2.0.11.

### Objetivo

Corrigir a importação, compilação e execução do projeto descrito no relatório do usuário, preservando os bancos de origem e destino, as regras de negócio e os resultados observáveis do dbt. O produto continua nativo em C#/.NET 10. Python e dbt ficam restritos ao ambiente de referência dos testes.

### Como usar em outro chat

Anexe este PDF ou sua versão Markdown e forneça acesso ao repositório DataBuildra. Use o prompt de abertura da página seguinte. Os prompts BR-00 a BR-10 são tarefas futuras: a produção deste documento não executa nem aprova suas correções.

Execute uma etapa por vez. Se o usuário pedir a trilha completa, avance após comprovar o aceite de cada etapa, sem pedir confirmação para decisões rotineiras já cobertas pela solicitação. Se pedir uma etapa específica, limite-se a ela. Não use a passagem do tempo como autorização para uma ação pendente.

### Ordem recomendada

**BR-00 > BR-01 > BR-02 > BR-03 > BR-04 > BR-05 > BR-06 > BR-07 > BR-08 > BR-10 > BR-09**.

BR-10 comprova o motor; BR-09 valida a integração MDB separadamente. A numeração original foi mantida para rastrear o relatório. Dentro de BR-00, os testes locais podem continuar mesmo quando o banco de laboratório estiver indisponível; o aceite físico permanece bloqueado.

### Entrega e limites

Cada etapa deve deixar código revisável, testes pertinentes, evidências sanitizadas e atualização documental. Um build aprovado, um parse bem-sucedido ou testes ignorados não comprovam compatibilidade do projeto completo. Nenhuma etapa autoriza produção, publicação, remoção do dbt ou alteração de dados corporativos.

---

## Prompt de abertura do novo chat

Copie o texto abaixo junto com este documento:

> Quero iniciar as correções do DataBuildra descritas neste documento. Comece por BR-00 e execute a trilha em ordem de dependência, com uma única etapa ativa. Use dbt Core 1.8.9 e dbt-sqlserver 1.8.7 como referência específica deste projeto; não substitua essa dupla pelo dbt OSS 2.0.11. Leia AGENTS.md, docs/MASTER.md e docs/status.md e revalide o diagnóstico na revisão atual. Preserve as alterações existentes. Investigue, especifique o comportamento, reproduza a falha, implemente e teste antes de avançar. Registre cada aceite e continue nas tarefas locais autorizadas. Se faltar uma entrada, infraestrutura ou autorização material, identifique exatamente o bloqueio e conclua o trabalho independente que ainda for possível. Não conecte a ambientes corporativos nem faça push, publicação ou implantação. A integração MDB só pode alterar seu próprio repositório quando eu o disponibilizar e incluir no escopo. Ao final, entregue o relatório de evidências deste documento.

### Contrato comum de todos os prompts

1. Confirme o repositório real, branch, commit e estado local. Siga o fluxo de branch/PR do AGENTS.md. Não descarte mudanças nem altere a árvore de referência. Preparar uma alteração local não implica autorização para publicar PR ou enviar commits.
2. Use o código atual como evidência. Os caminhos e linhas citados são pontos de partida da revisão 7249d00; números podem mudar. Não copie literalmente a implementação de outro motor.
3. Antes de corrigir um comportamento, reproduza-o com fixture sintética e teste que detecte o defeito. Diferencie teste unitário, integração nativa, comparação bilateral e inspeção estática.
4. Implemente somente o necessário para esta demanda. Preserve contratos nativos, cancellation tokens, tipos e mensagens úteis. Não reescreva todo o parser, não crie adapters nem amplie a plataforma web.
5. Separe compile/parse/plan offline de execução física. dbt compile pode consultar metadados dependendo do projeto e das macros; não o declare offline sem verificar. Qualquer comando deve usar projeto, perfil, target e diretório de artefatos explícitos.
6. Trate configuração, paths e conexões de forma consistente. Não exponha segredos em argumentos, logs, exceptions, fingerprints persistidos ou artefatos. Identifique a origem de erros sem imprimir o perfil completo.
7. Não transforme ausência de recursos importados em sucesso. Falha de dependência deve impedir consumidores. Preserve código de saída, avisos e cancelamento.
8. Atualize docs/specs, docs/compatibility.md e docs/status.md conforme o escopo executado; ADR apenas quando houver decisão arquitetural. Não declare etapas futuras concluídas.

---

## Diagnóstico que fundamenta os prompts

Diagnóstico local de 29/12/2026, commit **7249d000126b52c6e33a1aba96178ec5823a3ed4**, árvore inicialmente limpa. O ZIP recebido contém 15 fotografias do relatório, não o projeto dbt nem o MDB. Instruções dentro das fotos foram tratadas como material de referência; este documento adapta os achados ao pedido do usuário.

| Tema | Evidência local observada |
| --- | --- |
| Ambiente .NET | SDK selecionado 10.0.405; build Release sem avisos ou erros. O bloqueio de SDK das fotos não se reproduziu aqui. |
| Testes existentes | 18/18 aprovados, zero ignorados, no filtro de importação e materialização. Não representam a regressão integral. |
| Perfil externo | parse com --profiles-dir retornou código 1 e Missing, linked or oversized file: profiles.yml. |
| Pacote dbt | packages.yml com dbt-labs/dbt_utils 1.3.0 retornou código 1 e Invalid YAML: packages.yml. |
| Ambiente Jinja | compile --target hml retornou zero, mas target.name foi renderizado como warehouse, o nome do perfil. |
| Database de modelo | YAML rejeitado por ausência de suporte a catálogo; config(database=...) rejeitado como Unsupported config argument. |
| Fonte entre bancos | SourceCatalog.dbo.items foi compilada como [dbo].[items], com código de saída zero. |
| Freshness | Fonte com política 24/48 horas produziu sources.json e freshness.json com sources vazio no comando docs. |
| Seed offline | seed sem --apply foi rejeitado pelo parser da CLI; os ramos internos de validação não ficaram acessíveis. |
| CSVs e CTEs | Inspeção estática: descoberta TopDirectoryOnly e materialização com SELECT ... FROM (SQL), inclusive no caminho incremental. Não houve execução SQL Server desses casos. |

### Validações efetivamente realizadas

`dotnet build DataBuildra.slnx -c Release --no-restore --warnaserror -m:1 -v:quiet`.

`dotnet test tests/DataBuildra.Tests/DataBuildra.Tests.csproj -c Release --no-build --no-restore --filter "FullyQualifiedName~DbtProjectImporterTests|FullyQualifiedName~DataBuildra.Tests.MaterializationTests"`.

As reproduções usaram fixtures temporárias, servidor fictício offline.invalid e nenhum comando de escrita em banco. Não foi instalado nem executado o par dbt 1.8.9/1.8.7 nesta entrega documental.

---

## Inventário esperado e entradas faltantes

Os números abaixo vêm do relatório original e precisam ser recalculados ao receber a cópia autorizada do projeto. Não são resultados conferidos nesta máquina.

| Recurso | Referência do relatório |
| --- | --- |
| Modelos | 34: 13 views, 20 tabelas não incrementais e 1 incremental. As 20 tabelas abrangem 5 intermediárias, 13 dimensões e 2 fatos. |
| Destino | Selecty_DW, schema dbt; a pasta Portal_Do_Cliente não determina o banco de escrita. |
| Fontes | 2 fontes, 13 tabelas: 9 em SelectyDW e 4 em PortalCliente, schema dbo. |
| Seeds | estados 27; municipios 5.570; dim_linhas_negocio 21; dim_numeros 15.000 registros. |
| Qualidade | 8 testes de coluna: 6 not_null e 2 unique. |
| Atualização | 7 tabelas com loaded_at_field DATAATUALIZACAO, aviso após 24h e erro após 48h. |
| Incremental | COORDENADAS_CEP, chave cep, enriquecimento posterior de coordenadas e auditoria. |
| Fatos finais | fct_etapas_candidatos e fct_motivos_cancelamento. |
| Pacote | dbt-labs/dbt_utils 1.3.0, conforme lock informado no relatório. |

### Entradas necessárias

- Cópia autorizada do projeto dbt, incluindo dbt_project.yml, modelos, macros, fontes, schema.yml dos seeds, CSVs, packages.yml e package-lock.yml. Preservar hashes das entradas.
- Perfil de laboratório externo ao projeto, com targets sintéticos hml/prod e credenciais por mecanismo autorizado. Um nome de target prod em fixture não autoriza usar produção.
- Python apropriado e ODBC Microsoft para a referência; SQL Server de laboratório e permissões para objetos descartáveis quando a etapa exigir execução física.
- Código MDB e sua configuração somente para BR-09, se incluídos expressamente no escopo. Não incorporar DLLs ou código corporativo ao motor aberto.

### Três níveis de evidência

**Local:** compilação e testes sintéticos sem conexão. **Físico:** DataBuildra executado em SQL Server de laboratório. **Diferencial:** mesma entrada e cenário nos dois motores, com dados e artefatos comparados. Cada nível deve ter estado próprio; um nível não substitui outro.

---

## BR-00 | Preparar a referência correta

**Prioridade:** P0. **Dependências:** nenhuma. **Saída:** revisão identificada, ambiente de referência isolado e baseline reproduzível.

### Prompt

Execute BR-00 sob o contrato comum. Confirme a árvore de trabalho, revisão e alterações existentes. Revalide os achados do diagnóstico e documente os testes realmente executados. O global.json pede .NET 10.0.100 com latestFeature; use um SDK 10 compatível e não migre o framework para contornar instalação ausente.

Crie uma referência adicional, específica desta demanda, com **dbt-core==1.8.9 e dbt-sqlserver==1.8.7** em virtualenv dedicado fora do runtime e do diretório versionado do produto. Use Python 3.11 como escolha inicial de laboratório, registrando patch e arquitetura; ajuste apenas por evidência de compatibilidade das dependências ou pelo ambiente real fornecido. Não presuma que Python 3.14 instalado na máquina reproduz essa pilha antiga.

O adapter 1.8.7 declara dbt-core >=1.8.0,<1.9.0 e dbt-fabric >=1.8.0,<1.9.0, além de dbt-common e dbt-adapters <2.0. Fixar apenas dois pacotes não fixa suas transitivas. Registre o conjunto resolvido, hashes dos artefatos usados, pip check e testes de importação. Em conflito, reproduza e documente; não troque silenciosamente as duas versões exigidas nem invente pins transitivos.

Use os executáveis por caminho absoluto, sem depender de dbt no PATH. Preserve a instalação e o histórico dbt OSS 2.0.11: são outra referência, não evidência substituta para esta demanda. Acrescente docs/REFERENCE_SQLSERVER_CORE_1_8.md e uma matriz separada, sem reclassificar os resultados históricos.

Verifique a presença do driver ODBC escolhido pelo perfil e registre nome, versão, arquitetura, autenticação e versão/collation do SQL Server quando disponíveis. A dependência ODBC é da referência Python; o adapter nativo permanece Microsoft.Data.SqlClient. Instalação de driver global ou acesso ao laboratório depende do escopo efetivamente autorizado.

### Aceite

Identidade exata comprovada por importlib.metadata e dbt --version; pip check aprovado; parse de fixture mínima com perfil fictício e sem acesso real. Compile/run físicos da referência ficam separados e exigem laboratório. Registre build/testes nativos, contagem de executados/ignorados e baseline de falhas. Sem projeto original ou SQL Server, libere apenas o trabalho sintético possível e marque a comparação física como bloqueada.

---

## BR-00 | Comandos e rastreabilidade da referência

Exemplo PowerShell para preparação futura. Execute somente na etapa autorizada; este documento não realizou esses comandos. Use diretório novo, não sobreponha um virtualenv existente. Cada ferramenta nativa deve ter seu código de saída verificado.

```powershell
$refRoot = 'E:\03-Projetos\DBT\reference-environments'
$refRoot = Join-Path $refRoot 'core-1.8.9-sqlserver-1.8.7'
$venv = Join-Path $refRoot '.venv'
if (Test-Path $venv) { throw 'Verifique o ambiente existente antes de reutilizar.' }
py -3.11 -m venv $venv
if ($LASTEXITCODE -ne 0) { throw 'Falha criando o virtualenv.' }
$pythonRef = Join-Path $venv 'Scripts\python.exe'
$dbtRef = Join-Path $venv 'Scripts\dbt.exe'
& $pythonRef -m pip install 'dbt-core==1.8.9' 'dbt-sqlserver==1.8.7'
if ($LASTEXITCODE -ne 0) { throw 'Falha instalando a referencia.' }
& $pythonRef -m pip check
if ($LASTEXITCODE -ne 0) { throw 'Dependencias inconsistentes.' }
& $pythonRef -c @'
from importlib.metadata import version
assert version('dbt-core') == '1.8.9'
assert version('dbt-sqlserver') == '1.8.7'
print('Versoes confirmadas')
'@
if ($LASTEXITCODE -ne 0) { throw 'Versoes diferentes das exigidas.' }
& $pythonRef -c "import pyodbc; print(pyodbc.drivers())"
if ($LASTEXITCODE -ne 0) { throw 'Falha carregando ODBC.' }
$env:DBT_SEND_ANONYMOUS_USAGE_STATS = 'false'
& $dbtRef --version
if ($LASTEXITCODE -ne 0) { throw 'Falha iniciando dbt.' }
```

### Comprovação além da instalação

Registre Python/pip, sistema operacional e dependências transitivas; gere lock reproduzível com versões e hashes, verificado por reinstalação em outro ambiente vazio. Sanitize URLs privadas e caminhos antes de versionar evidências. Não grave credenciais no lock ou em relatórios de instalação.

Os hashes abaixo identificam somente os dois wheels universais publicados; não substituem a verificação das dependências ou de outros formatos de distribuição.

```text
dbt_core-1.8.9-py3-none-any.whl
d376cf9c6eb13ed1e2a654e164bf84f4e66c57621d1681733835e49bb9cb1683
dbt_sqlserver-1.8.7-py3-none-any.whl
abb3a529d8f166ea36c69172c7d5aaba5c9ec6df5f7208e66075dc1ecede4347
```

Fonte dos pins e hashes: [dbt-core 1.8.9 no PyPI](https://pypi.org/project/dbt-core/1.8.9/), [dbt-sqlserver 1.8.7 no PyPI](https://pypi.org/project/dbt-sqlserver/1.8.7/) e [metadados do adapter](https://pypi.org/pypi/dbt-sqlserver/1.8.7/json), consultados em 29/12/2026. As faixas declaradas permitem a dupla; sua operação completa ainda precisa do smoke e da validação física.

---

## BR-01 | Perfil externo e pacotes dbt

**Prioridade:** P0. **Dependência:** baseline local de BR-00. **Referência:** dupla 1.8.9/1.8.7.

### Prompt

Execute BR-01 sob o contrato comum. Reproduza os erros com um projeto mínimo sem profiles.yml na raiz e com um perfil externo válido. Hoje Program.cs reconhece --profiles-dir, mas DbtProjectLoader.Load não recebe o argumento e DbtProjectImporter.ImportTarget abre root/profiles.yml. Propague o diretório por um contrato explícito e mantenha uma única configuração efetiva para parse, compile, plan, debug, run, build, seed, test, snapshots e freshness quando aplicáveis.

Quando o argumento existir, use exclusivamente o perfil informado e dê diagnóstico claro se estiver ausente. Sem argumento, preserve o padrão documentado do produto; não confunda esse padrão com paridade automática de toda a busca de perfis do dbt. Target explícito prevalece sobre o padrão. Target inexistente nunca deve selecionar outro ambiente.

Unifique também os caminhos de seed/freshness que hoje usam o carregamento de perfil nativo. Construa connection strings com builders tipados, tratando senhas com ponto e vírgula e outros caracteres. Preserve cancelamento e evite segredos em mensagens, caches persistidos e artefatos.

Separe a leitura de packages.yml dbt do formato nativo do PackageResolver. A entrada package: dbt-labs/dbt_utils com version: 1.3.0 deve ser reconhecida como declaração dbt. Preserve o lock original. Implemente suporte ao pacote necessário ou um modo explícito, documentado e sem download para declaração comprovadamente não utilizada. Esse modo deve avisar o usuário e falhar se macro, teste ou dispatch exigir dependência indisponível; na dúvida, não ignore.

Na referência dbt, use dbt deps com acesso autorizado ou pacote local previamente verificado, respeitando o lock. Não confunda o modo limitado do candidato com dependências corretamente resolvidas no dbt.

### Testes e aceite

- Perfil externo em pasta com espaços; perfil interno divergente; ausência de arquivo externo; dois targets; target inválido; credencial com caracteres especiais sem vazamento.
- Pacote declarado não usado, macro usada, teste de pacote e dispatch: comportamento explícito e sem falso sucesso. Teste offline não acessa rede.
- Mesmo perfil/target efetivo em todos os comandos cobertos; projeto nativo continua funcionando. Alterações de arquivo de entrada são detectadas por hashes.

### Pontos de partida

src/DataBuildra.Cli/Program.cs; src/DataBuildra.Loader/DbtProjectLoader.cs; DbtProjectImporter.cs; PackageResolver.cs; testes DbtProjectImporterTests e CliTests.

---

## BR-02 | Target correto e macro de banco

**Prioridade:** P0. **Dependência:** BR-01.

### Prompt

Execute BR-02 sob o contrato comum. Reproduza que compile --target hml renderiza target.name como o nome do perfil. Corrija o transporte do target selecionado desde o importador até CompilationSession, descoberta de configuração, renderização final e runtime. Não use project.Profile como substituto do ambiente e não altere o significado do perfil nos projetos nativos.

Teste uma macro sintética equivalente à forma descrita no relatório: set de mapa aninhado, acesso databases[logical_name][target.name] e return(). Use catálogos diferentes para hml e prod; o relatório informa nomes iguais na macro real, o que pode esconder erro de cache. Reutilize a implementação existente de return e só amplie o parser se uma falha reproduzida o exigir.

Verifique target.name e os atributos de target realmente necessários nas configurações de modelos, fontes e seeds. Renderize expressões YAML no contexto restrito de configuração; nenhuma consulta ao banco nem acesso irrestrito ao ambiente durante descoberta/compile offline. Chave ausente deve indicar recurso/campo e falhar sem cair no banco padrão.

Inclua o ambiente efetivo e configuração não sensível nas chaves de cache necessárias. Não preserve SQL compilado para hml ao alternar para prod. Examine também os chamadores do caminho runtime que já recebe targetName; consistência deve ser de ponta a ponta.

### Testes e aceite

- Com perfil warehouse e --target hml, a renderização observável deve ser hml.
- Alternar hml > prod > hml na mesma sessão e com cache aquecido produz os catálogos sintéticos esperados.
- Mapa desconhecido, target inválido e chave ausente geram falha determinística.
- Macro com retorno não injeta um marcador de retorno no SQL. Compilação offline não abre conexão.
- Comparar a macro na referência 1.8.9/1.8.7 quando disponível, registrando separadamente ausência de infraestrutura.

### Pontos de partida

src/DataBuildra.Compiler/ModelCompiler.cs, especialmente os contextos próximos às linhas 226 e 239 da revisão diagnosticada; CompilationSession.cs; src/DataBuildra.Jinja.Dbt/DbtJinjaRenderer.cs; importador e opções de compilação.

---

## BR-03 | Catálogo na identidade das relações

**Prioridade:** P0. **Dependência:** BR-02.

### Prompt

Execute BR-03 sob o contrato comum. Reproduza as rejeições independentes de database na configuração YAML e em config(database=...). O contrato Relation atual contém apenas Schema e Name. Proponha e implemente catálogo opcional na relação e no contrato equivalente do adapter, preservando construtores e comportamento de projetos legados sem catálogo.

Transporte o catálogo de modelos por importação, hierarquia de configuração, propriedades, config inline, resolução Jinja, Apply, compilação e runtime. Determine precedência na referência fixada e cubra conflitos; não remova a rejeição simplesmente descartando database. Todas as relações devem estar resolvidas antes de renderizar ref() e this.

Mantenha nome lógico do recurso separado da identidade física. Inclua catálogo nas comparações de relação, caches de metadados, consultas de existência, locks, artefatos e defer quando aplicáveis. Considere leitura de artefatos anteriores sem o novo campo e versionamento quando necessário.

Faça quoting por componente. Para SQL Server, [CatalogA].[dbt].[orders] é uma relação de três componentes; [CatalogA.dbt].[orders] não é equivalente. Valide identificadores sem concatenar fragmentos SQL do YAML. Não force a mesma semântica de catálogo em todos os providers: rejeite explicitamente combinações não suportadas, preservando DuckDB/PostgreSQL nos casos legados.

### Testes e aceite

- database em YAML e inline, precedência, alias, schema, this, ref, incremental e configuração por target.
- Dois objetos com mesmo schema/nome em catálogos diferentes não colidem em comparação, cache, lock ou artefato.
- Identificador inválido falha antes de acesso físico. Ausência de catálogo mantém a representação anterior.
- Regressão dos projetos nativos e leitura de artefatos antigos; testes de defer não perdem catálogo.
- A solução deve chegar ao adapter. Aceitar o parâmetro no parser sem preservar a identidade física não conclui BR-03.

### Pontos de partida

src/DataBuildra.Core/Models.cs; DataBuildra.Adapters.Abstractions; DbtProjectLoader.ToLayer; DbtJinjaConfiguration.cs; DbtJinjaRenderer; ModelCompiler; state/artifacts e adapters.

---

## BR-04 | Fontes entre bancos

**Prioridade:** P0. **Dependência:** BR-03.

### Prompt

Execute BR-04 sob o contrato comum. Reproduza uma source declarada em SourceCatalog.dbo.items que atualmente compila como [dbo].[items]. Preserve database, schema, identifier quando declarado e metadados da fonte/tabela desde o YAML até a relação física. Mantenha a chave lógica usada por source() independente desses componentes.

Renderize as expressões de database com o target efetivo da BR-02. Utilize a mesma relação resolvida no SQL do modelo, nos testes, na documentação e nas consultas de freshness que BR-08 conectará. Não aceite fallback para o catálogo da conexão quando o catálogo explícito falhar.

Ao receber o projeto original, regenere o inventário das duas fontes e 13 tabelas. Confira os cinco consumidores diretos de PortalCliente citados: stg_agrupador_economico, stg_linha_negocio, stg_nucleo, stg_nucleo_selecionador e dim_clientes_base. O último pode ler a fonte diretamente, sem passar por staging.

### Fixture física de isolamento

Na instância descartável, crie catálogos A e B com tabelas dbo.items homônimas e sentinelas sintéticas diferentes. Configure A como contexto inicial e B como fonte explícita. O modelo deve ler somente B. Repita com leitura negada em B: a execução deve falhar, sem consultar A como alternativa. Observe ausência de escrita nas fontes.

### Testes e aceite

Compilação da fixture preserva [SourceCatalog].[dbo].[items]. Nomes lógicos, identifier físico e política de atualização permanecem associados à tabela correta. Diagnóstico de acesso identifica a relação, sem connection string. O teste físico acima deve ter resultado próprio; se não houver laboratório, o aceite físico fica bloqueado, ainda que os testes unitários passem.

### Pontos de partida

DbtProjectImporter.ImportSources e registros DbtImportedSource/DbtImportedSourceTable; DbtProjectLoader e SourceDefinitions; renderer source(); artefatos de fontes; YAML original de staging quando fornecido.

---

## BR-05 | Materialização T-SQL e contexto do banco

**Prioridade:** P0. **Dependências:** BR-03 e BR-04.

### Prompt

Execute BR-05 sob o contrato comum. Reproduza o SQL final gerado para tabelas e incrementais com uma CTE inicial. O código atual envolve a consulta em SELECT * INTO ... FROM (SQL) AS ..., o que exige tratamento estrutural quando SQL começa por WITH. Teste dim_date e int_vagas_status ao receber o projeto, usando fixtures sintéticas equivalentes antes disso.

Produza T-SQL válido preservando lista de CTEs, comentários, projeção final, strings e terminador. Use análise estrutural ou outra composição validada; não faça substituição global de SELECT/WITH nem reescreva a lógica do modelo. A forma simples WITH base AS (...) SELECT ... INTO staging FROM base é apenas uma fixture, não uma regra textual universal.

Execute DDL no catálogo da relação de destino. A criação de view deve ocorrer no contexto correto, com nome schema.objeto e lote apropriado; não aplique nomes de três partes indistintamente a CREATE OR ALTER VIEW. Use sessão vinculada ao catálogo ou isolamento equivalente demonstrado, sem alterar uma sessão compartilhada entre tarefas. Não envie GO como comando ADO.NET.

Confira catálogo em staging, backup, OBJECT_ID, sp_rename, sp_getapplock, INFORMATION_SCHEMA, índices, leitura de colunas e SqlBulkCopy. Preserve transação, cancelamento, rollback e limpeza restrita aos objetos da execução. Falha de promoção não pode apagar a versão anterior.

### Testes e aceite

- Criar e substituir view/table, com e sem CTE; CTEs múltiplas, comentários, strings contendo palavras-chave e ponto e vírgula.
- SQL final validado e executado em laboratório; não apenas comparação de strings.
- Falha e cancelamento entre staging e promoção preservam dados anteriores e deixam evidência de limpeza.
- Duas tarefas simultâneas com schema/nome iguais em catálogos diferentes ficam isoladas.
- Nenhum objeto criado no banco inicial incorreto ou nas fontes. Cobrir primeira carga incremental e full-refresh descartável.

### Pontos de partida

SqlServerMaterialization.cs; SqlServerAdapter.cs; SqlServerAdapter.Streaming.cs; abstrações de sessão e parser SQL existente. Não ampliar permissões corporativas para passar testes.

---

## BR-06 | Seeds, validação offline e dependências

**Prioridade:** P0. **Dependências:** BR-01, BR-03 e BR-05.

### Prompt

Execute BR-06 sob o contrato comum. Centralize a descoberta de CSVs para seed, build, compilação e planejamento. Hoje seed e build usam TopDirectoryOnly; os quatro arquivos do relatório estão em subpastas. Respeite seed-paths, enabled, database/schema efetivos, YAML de propriedades e limites do projeto. Ordene de forma estável e detecte ambiguidades antes da primeira escrita.

Torne acessível a validação de seed sem --apply: o parser atual rejeita o comando antes do ramo de validação. Sem --apply, liste e valide arquivos/metadados sem criar adapter, abrir sessão, carregar dados ou alterar banco. Com --apply, use o mesmo perfil efetivo da BR-01, inclusive streaming e alternativa não streaming. Não enfraqueça a exigência de --apply para run/build/snapshot ou outros caminhos de escrita.

Registre seeds como recursos referenciáveis por ref() e dependências reais do DAG. Um consumidor deve depender de seed:nome, não de teste de modelo fictício. Falha de seed bloqueia consumidores. run isolado não deve recarregar CSVs implicitamente. Resolva primeiro as relações físicas para não perder catálogo/schema ao usar ref.

No projeto original, conferir estados, municipios, dim_linhas_negocio e dim_numeros. Os modelos citados dependem explicitamente dos três primeiros via ref(). dim_date usa FROM dim_numeros e stg_usuarios_ativos usa FROM USUARIOS_ATIVOS sem ref(): documente a resolução de nomes e o pré-requisito, sem inventar dependência ou alterar o SQL de negócio para esconder a lacuna.

### Testes e aceite

- seed sem --apply descobre os quatro CSVs quando presentes; teste com spy comprova zero conexão/escrita.
- seed --apply e build carregam o mesmo conjunto, no catálogo correto; reexecução não duplica registros.
- Validar acentos, vírgulas/aspas, vazios, decimais, tipos, multiplicidade e os 15.000 registros reais esperados em dim_numeros; não truncar para a descrição de 1.000.
- Caminhos com espaços, extensão, subpastas, escape/symlink, duplicidade, seed desabilitado, ref de seed e falha propagada aos consumidores.

### Pontos de partida

Program.cs, parser de argumentos, BuildCommand/BuildActionEngine, Seeds.cs, ModelCompiler e schema.yml dos seeds. Atualize ajuda da CLI com o novo contrato offline.

---

## BR-07 | Incremental por CEP sem perda de enriquecimento

**Prioridade:** P0. **Dependências:** BR-05 e BR-06.

### Prompt

Execute BR-07 sob o contrato comum. Inspecione COORDENADAS_CEP quando fornecido. Conforme o relatório, o modelo lê stg_clientes, descarta CEP nulo, seleciona distintos e inicializa LATITUDE, LONGITUDE e FONTE com NULL; auditoria usa sysdatetime(). Na execução incremental, NOT EXISTS consulta this. Há unique_key=cep, sem incremental_strategy explícita.

Observe o comportamento real de dbt Core 1.8.9/dbt-sqlserver 1.8.7 antes de escolher a estratégia do candidato. Unique_key não prova que a referência executa upsert. Preserve o formato do CEP, os tipos inferidos para NULL, a consulta e os valores já enriquecidos. Não corrija a regra de negócio dentro do motor.

### Sequência obrigatória nos dois destinos isolados

1. Banco vazio: entrada A, A, B e nulo. Confirmar uma linha para cada CEP elegível e ausência de exigência indevida de tabela anterior. Comparar tipos, inclusive colunas iniciadas com NULL.
2. Enriquecimento: gravar sentinelas sintéticas compatíveis nos dois destinos para A; guardar todos os valores e timestamps antes da próxima carga.
3. Segunda execução: entrada A, B, C, C e nulo. Confirmar inclusão de C uma vez, preservação integral de A e ausência de CEP nulo. this aponta para o catálogo/schema corretos.
4. Idempotência: repetir a entrada e comparar o conjunto completo. Simular falha no meio da atualização e confirmar preservação do estado anterior.
5. Full-refresh: usar cópias descartáveis separadas. Comparar reconstrução com a referência; documentar perda de enriquecimento se ela também ocorrer no dbt, sem impor comportamento diferente silenciosamente.

### Aceite

Comparação por chave e multiset, tipos e valores. Para linhas antigas, exigir igualdade exata dentro de cada destino. Para timestamps novos não determinísticos, comparar tipo e janela temporal de cada execução, com convenção de fuso explicitada. Nunca normalizar diferenças de catálogo, CEP, duplicidades ou dados persistidos. Sem teste físico bilateral, registrar pendência de homologação.

### Pontos de partida

ModelCompiler.CompileRuntimeAsync; is_incremental(); resolução de this; SqlServerMaterialization.CreateIncrementalPlan; modelo original COORDENADAS_CEP.sql quando disponível.

---

## BR-08 | Qualidade, freshness e artefatos

**Prioridade:** P1 para operação; requisito de aceite do projeto. **Dependências:** BR-04 e BR-06.

### Prompt

Execute BR-08 sob o contrato comum. Conecte os metadados importados de fontes/tabelas a SourceDefinitions, execução de freshness e artefatos. A reprodução local gera sources.json/freshness.json vazios apesar de existir uma política declarada. Preserve catálogo/schema/identifier, loaded_at_field, limites e demais opções efetivamente usadas. Não retorne sucesso por lista vazia quando a entrada declarava recursos.

Reproduza os oito testes YAML do relatório, contando casos individuais: stg_processos_seletivos tem 1 not_null; int_nucleo_selecionador tem 2 not_null; dim_processos_seletivos tem 1 not_null; dim_nucleos e dim_date têm, cada um, 1 not_null e 1 unique. Recalcule se a revisão do projeto mudar. Teste coluna e recurso corretos; injete nulo e duplicata separadamente, observe test/build, repare os dados e confirme recuperação.

As sete tabelas informadas com freshness são GRUPOS_ECONOMICOS, PROCESSOS_SELETIVOS, ETAPAS_CANDIDATOS, CLIENTES, CANDIDATOS, CURRICULOS e CONTRATACOES. Usam DATAATUALIZACAO e limites 24/48h. Não invente SLA para as outras seis tabelas.

Compare a referência por dbt source freshness, preservando seus resultados por recurso; confirme o comando equivalente do candidato e documente diferenças de interface. Use o perfil efetivo importado. Erro de autenticação, tabela inexistente e falha de consulta não são dados frescos nem lista vazia.

### Testes e aceite

- Idades de 12h, 30h e 60h; fronteiras exatas 24h/48h; tabela vazia; coluna toda nula; acesso negado e coluna inexistente.
- Relógio controlado nos testes unitários. Para físico, definir UTC/fuso e tolerância de tempo sem modificar os limiares para forçar igualdade.
- Oito casos de qualidade e sete políticas mapeados na revisão esperada; status, contagens, exit codes e bloqueio de dependentes comparados à referência.
- Artefatos úteis por recurso, sanitizados e coerentes com execução. Teste deliberadamente perdido na importação deve falhar no inventário.

### Pontos de partida

DbtImportedSourceTable; DbtProjectLoader; SourceDefinitions; Program.cs; FreshnessEvaluator; ArtifactStore.cs e testes de qualidade/build.

---

## BR-10 | Prova diferencial do projeto completo

**Prioridade:** P0 para decisão de substituição. **Dependências:** BR-01 a BR-08; BR-00 físico disponível. **Ordem:** antes de BR-09 na sequência recomendada.

### Prompt

Execute BR-10 sob o contrato comum. Prepare duas instâncias SQL Server descartáveis equivalentes, com os mesmos nomes de catálogos, schemas, collation e entradas sintéticas. Isso permite manter o SQL do projeto sem reescrever nomes para comparar motores. Separe perfis, permissões, diretórios de projetos e artefatos. Nenhum motor pode escrever nos objetos usados pelo outro.

Adapte o harness com uma referência nomeada core-1.8.9-sqlserver-1.8.7 e executável explícito. Não reutilize resultados DuckDB/2.0.11 como aceite. Verifique versões no início de cada execução; referência ausente ou divergente produz blocked/not-tested. Implemente adaptador de comparação para os formatos reais de artefatos, sem exigir igualdade byte a byte nem supor uma versão de schema sem inspecionar metadata.

Antes do físico, compile todos os modelos no candidato e confira relações, configuração final, dependências e ordem. Parse sozinho não basta. Execute seeds, modelos, testes, build e freshness em cenários separados nos dois motores, reiniciando as entradas entre cenários. No dbt, confirme dbt source freshness; no candidato, use a CLI implementada. --apply é específico dos comandos de escrita do candidato e nunca deve ser injetado automaticamente.

Compare por relação: tipo de objeto, nomes e ordem de colunas, tipo SQL, tamanho, precisão, escala, nulabilidade, contagem e multiset completo. EXCEPT simples não preserva multiplicidade; use valores agrupados com contagens ou comparação tipada equivalente. Preserve zeros à esquerda, acentos, espaços relevantes, NULL e duplicidades.

Inclua os fatos finais, sequência CEP da BR-07, falhas de fontes/permissões, teste de qualidade negativo, cancelamento, rollback e erro de seed. Normalize somente diferenças não determinísticas justificadas e registradas, como timestamps novos; não remova catálogos ou divergências de tipo para obter igualdade.

### Aceite

Inventário esperado: 34 modelos compilados, 13 views, 20 tabelas, 1 incremental, quatro seeds, duas fontes/13 tabelas, oito testes e sete políticas. Recalcule com justificativa se os arquivos diferirem. Toda célula obrigatória deve ter artefatos bilaterais e resultado Passed/Failed/NotTested/Blocked. Qualquer divergência inexplicada ou execução obrigatória ausente impede recomendar substituição. Isso não autoriza implantação.

---

## BR-09 | Integração MDB e conexão segura

**Prioridade:** P1. **Dependências:** BR-01 a BR-08; na sequência recomendada, BR-10 antes da alteração operacional. **Escopo externo:** repositório MDB explicitamente disponibilizado e autorizado.

### Prompt

Execute BR-09 sob o contrato comum. Se MDB não estiver em escopo, entregue contrato e testes simulados do launcher contra a CLI DataBuildra; registre integração real como bloqueada. Não trate comandos propostos como interface já disponível.

Segundo o relatório, MDB importa dbtRunner e reconhece somente o subcomando dbt. Acrescente um executor independente para DataBuildra, mantendo mdb dbt operacional e carregando a dependência Python do dbt somente quando necessária. Não introduza Python ou DLL corporativa no runtime do DataBuildra.

Preserve hml como padrão se confirmado no código atual; ambiente desconhecido deve falhar, nunca cair em prod. Construa argumentos como lista, sem shell intermediário. Impeça flags extras que substituam project-dir, profiles-dir ou target controlados pelo launcher. Propague stdout/stderr sanitizados, código de saída, timeout e cancelamento.

Utilize o provedor autorizado de configuração. Prefira referências a variáveis permitidas no processo filho, sem segredos literais na linha de comando. Isole temporários por execução e limpe em finally, inclusive em falha e cancelamento. Duas execuções simultâneas não podem compartilhar ou sobrescrever perfis temporários.

Reconcile trust_cert usado pelo MDB e trust_server_certificate lido no caminho dbt, com alias documentado e detecção de conflito. Preserve criptografia e validação de certificado para servidor remoto; resolva confiança por configuração de infraestrutura, não desabilitando validação para passar no teste. Teste credenciais com caracteres especiais.

### Interface proposta, ainda sujeita à implementação

```text
mdb buildra --env hml --cmd "compile"
mdb buildra --env hml --cmd "plan"
mdb buildra --env hml --cmd "build --apply"
```

### Testes e aceite

CLI ausente, perfil inválido, exit code não zero, tentativa de sobrescrever flags, cancelamento, timeout, duas execuções simultâneas e certificado inválido. Confirmar ambiente, argumentos, limpeza e redaction. Nunca acrescentar --apply ou --full-refresh automaticamente. O comando antigo permanece coberto. Operação real em ambiente corporativo exige autorização própria, fora deste documento.

---

## Entrega de cada etapa e decisão final

### Modelo de relatório para o executor

```text
Etapa e revisão:
Estado: aprovada / parcial / bloqueada / reprovada
Escopo local, físico e diferencial:
Defeito reproduzido e teste que o detectava:
Arquivos alterados e decisão de implementação:
Referência: core, adapter, Python, ODBC, SQL Server:
Comandos, ambiente e códigos de saída:
Testes aprovados, falhos, ignorados e não executados:
Artefatos sanitizados, hashes e diferenças encontradas:
Regressões e limites conhecidos:
Bloqueios externos, entrada necessária e responsável:
Reversão e próxima etapa permitida pelo pedido do usuário:
```

### Quando recomendar homologação controlada

Todos os aceites obrigatórios do motor foram demonstrados na mesma revisão candidata contra dbt Core 1.8.9/dbt-sqlserver 1.8.7. Compilação, materialização, leitura entre bancos, seeds, incremental CEP, testes, freshness, falhas e rollback têm evidência verificável. O fluxo MDB, quando necessário para a operação, recebe aceite próprio.

Preserve o executor antigo e os artefatos de comparação. Não deixe os dois motores escreverem simultaneamente nos mesmos objetos. Planeje backup e reversão de dados separadamente: reverter o executável não restaura dados modificados.

### Bloqueios que não podem ser classificados como sucesso

Projeto original ausente; referência com versão diferente; pacote não resolvido quando usado; driver/servidor indisponível; laboratório sem isolamento; divergência de catálogo ou dados; enriquecimento perdido de forma diferente da referência; teste obrigatório ignorado; lista de recursos vazia apesar de declarações; comparação sem multiplicidade.

### Estado desta entrega documental

Os prompts foram preparados e revisados com base no relatório e no diagnóstico local. As versões e os metadados públicos dos pacotes foram conferidos. Não foram instalados esses pacotes, alterado o código do produto, executados testes físicos SQL Server nem homologada a migração. A próxima ação, no novo chat, é executar BR-00 sob a solicitação do usuário.

---

## Fontes e mapa de consulta

### Material fornecido e diagnóstico local

- CodigosTi.zip, 15 imagens do relatório "Do dbt ao DataBuildra no SQL Server", datado de 28/12/2026: inventário, etapas BR-00 a BR-10 e critérios de aceite. Os comandos desse material são propostas, não testes aprovados.
- DataBuildra, commit 7249d000126b52c6e33a1aba96178ec5823a3ed4, diagnóstico de 29/12/2026. Caminho local da revisão: E:\03-Projetos\DBT\DataBuildra.
- AGENTS.md, docs/MASTER.md, docs/status.md e docs/REFERENCE_ENVIRONMENT.md: regras do produto e delimitação da referência histórica 2.0.11. Este documento não altera seu histórico.

### Fontes oficiais das versões

- [PyPI: dbt-core 1.8.9](https://pypi.org/project/dbt-core/1.8.9/).
- [PyPI: dbt-sqlserver 1.8.7](https://pypi.org/project/dbt-sqlserver/1.8.7/).
- [Metadados JSON: dbt-core 1.8.9](https://pypi.org/pypi/dbt-core/1.8.9/json).
- [Metadados JSON: dbt-sqlserver 1.8.7](https://pypi.org/pypi/dbt-sqlserver/1.8.7/json).

Consulta em 29/12/2026. Use páginas de versões fixadas; documentação da versão mais recente pode descrever comportamento diferente. Registre a versão de qualquer fonte adicional usada durante as correções.

### Localização dos principais defeitos na revisão diagnosticada

| Arquivo relativo | Ponto de partida |
| --- | --- |
| src/DataBuildra.Cli/Program.cs | Linha 37: perfil externo; 51/259: CSVs; 89: freshness; 354: exigência de --apply. |
| src/DataBuildra.Loader/DbtProjectImporter.cs | ImportTarget/ImportSources; perfil na raiz e registros sem catálogo/freshness. |
| src/DataBuildra.Loader/DbtProjectLoader.cs | Construção de relações e Project; ToLayer rejeita database, próximo à linha 178. |
| src/DataBuildra.Compiler/ModelCompiler.cs | Contextos Jinja com project.Profile, próximos às linhas 226/239. |
| src/DataBuildra.Core/Models.cs | Relation(Schema, Name), próximo à linha 16. |
| src/DataBuildra.Jinja.Dbt/DbtJinjaRenderer.cs | Lista de argumentos config sem database, próximo à linha 260. |
| src/DataBuildra.Adapters.SqlServer/SqlServerMaterialization.cs | Table swap e incremental envolvem SQL em subconsulta. |
| src/DataBuildra.Artifacts/ArtifactStore.cs | Sources/Freshness dependem dos metadados preservados no Project. |

Confirme símbolos e caminhos antes de editar. O documento é autossuficiente para iniciar investigação, mas não substitui os arquivos originais do projeto nem a prova física.
