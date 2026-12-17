# P35 — Recursos avançados

## Escopo autorizado

P35 é a única etapa autorizada após P28-HF.12. Ela introduz contratos nativos
para contratos de modelo e versões, access/groups, exposures, métricas básicas
e execução isolada de procedures/extensões. P36–P40 permanecem fora de escopo.

## Contratos auditados

- `ModelContractValidator` valida colunas ausentes/extras, tipo e
  enfraquecimento de nulabilidade; `ModelVersionResolver` resolve somente
  versões declaradas e sinaliza depreciação.
- `AccessPolicy` restringe recursos `private` ao package e grupo do chamador,
  `protected` ao package e libera somente recursos `public`.
- `ExposureValidator` exige owner e dependências existentes.
- `MetricSqlCompiler` produz SQL com identifiers quoted e valores
  parametrizados, rejeitando dimensões/medidas desconhecidas e joins que
  provoquem fan-out.
- `ProcedurePlanner` requer opt-in, dependências explícitas e parâmetros
  declarados/fortemente tipados; valores nunca são interpolados no SQL.
- Procedures e filtros de métricas verificam o tipo CLR efetivo além do
  discriminador de `TypedValue`, rejeitando valores declarados incorretamente.
- A execução de procedure deve validar o opt-in e os parâmetros, exigir que
  todas as dependências declaradas estejam concluídas, rejeitar adapters que
  não sejam SQL Server antes de abrir sessão e encaminhar o cancelamento.
  Nenhuma transação ou retry implícito é garantido.
  `ProcedureExecutor.ExecuteAsync` implementa esse contrato como API: a lista
  de dependências concluídas é fornecida pelo chamador confiável, não pelo DAG.
  O teste usa adapter fake; execução contra SQL Server físico não foi validada.
- Para composição no scheduler, a ação de procedure deve mapear cada `NodeId`
  declarado a uma ação pai pelo valor completo (`NodeId.Value`). O scheduler
  rejeita pais ausentes e não chama a procedure quando um pai falha. A ação é
  destinada à execução pelo `BuildActionEngine`, não à invocação direta.
  `ProcedureBuildAction.Create` implementa essa composição para consumidores
  do SDK; o comando `build` da CLI ainda não cria essas ações.
- A declaração nativa inicial de procedures usa `procedures` em
  `databuildra.yml`, com `schema`, `name` e `depends_on` como nomes de modelos
  locais. Apenas procedures sem parâmetros são aceitas nesta primeira camada;
  nomes desconhecidos, duplicados e campos inválidos devem falhar no parse.
  O comando `build --apply --allow-procedures` exige SQL Server, rejeita
  seleções/exclusões nesta versão e agenda a procedure depois dos testes dos
  modelos declarados. A autorização e o adapter são validados antes de hooks.
- `ExtensionProcessRunner` executa somente executáveis aprovados por SHA-256,
  sob diretório permitido, com environment allowlisted, timeout, limite de
  saída e término da árvore filha. O contrato major incompatível é recusado.
- Contratos declarativos usam `contracts` em `databuildra.yml`, com `latest`,
  versões únicas e colunas (`name`, `data_type`, `nullable`). O loader expõe
  `ProjectAdvancedDefinitions` para consumidores do SDK e rejeita versão
  `latest` ausente, duplicada ou não declarada.
- Access/groups declarativos usam `access` com `level` (`private`, `protected`
  ou `public`) e `group`; o loader materializa `GovernedModel` por modelo e
  rejeita níveis desconhecidos.
- Exposures declarativos usam `exposures` com `kind`, owner, URL absoluta
  `http(s)` e `depends_on` em modelos locais; o loader rejeita URL inválida e
  dependências desconhecidas.
- Métricas declarativas usam `metrics` com `model` e `measure`; o loader
  materializa `MetricDefinition` e rejeita modelos desconhecidos. Dimensões,
  joins e filtros continuam definidos pela API semântica tipada.

## Limites

Os demais contratos avançados são APIs nativas em `DataBuildra.Advanced`;
procedures sem parâmetros têm declaração YAML/CLI. Procedures são renderizadas com a
sintaxe atual do contrato SQL Server. A extensão é isolada em processo, não em
sandbox de sistema operacional: o binário aprovado continua código confiável.
Não há alegação de compatibilidade dbt para esses recursos.

## Aceite e bloqueio atual

Em 15/12/2026, a execução física de procedure foi validada em SQL Server local
`SQLEXPRESS02`, usando banco descartável e autenticação integrada. A fixture
confirmou a cadeia modelo → teste → procedure e o efeito da procedure; o banco
foi removido ao final. A regressão geral continua limitada por dependências de
ambiente não configuradas (dbt/MiniJinja e PostgreSQL), sem contar esses
portões como aprovação.

O portão final de P35 foi aprovado em 15/12/2026: build Release sem avisos ou
erros e regressão configurada 333/333 (dbt OSS 2.0.11, MiniJinja 2.5.0,
PostgreSQL 17 descartável), sem ignorados. P35 está concluído; P36–P40 seguem
suspensos e não foram iniciados.

Atualização: o SDK 10.0.405 compilou a solução. As leituras de stdout e stderr
agora são observadas concorrentemente com a saída do processo: exceder o limite
encerra o filho e retorna erro sem esperar o timeout. Os testes adversariais
reproduziram a falha anterior e passaram após a correção. A suíte configurada
passou 323/323. A investigação anterior sobre o SDK 10.0.300 é histórica.
O aceite integral permanece em avaliação: os recursos descritos são APIs, sem
integração declarativa YAML/CLI ou execução física de procedures demonstrada.

Os 15 casos de `AdvancedFeaturesTests` cobrem cada contrato e a execução
isolada de extensão, mas foram executados com `--no-build`, contra artefatos
preexistentes. Em 14/12/2026, o build Release não pôde ser validado porque o
SDK .NET 10.0.300 instalado falha ao resolver
`Microsoft.NET.SDK.WorkloadAutoImportPropsLocator` e
`Microsoft.NET.SDK.WorkloadManifestTargetsLocator` (`MSB4276`). Até a
infraestrutura de SDK ser corrigida, P35 permanece bloqueado e nenhum desses
resultados conta como aceite final.

Na revalidação, `dotnet --info` também não conseguiu consultar o Service
Control Manager para inspecionar workloads (`Access denied`). Isso confirma que
o reparo demanda privilégios/instalação fora do repositório; ele não deve ser
contornado por mudanças no produto.

Foram descartados dois atalhos: o SDK 11.0.101 reproduz os locators ausentes e
`MSBuildEnableWorkloadResolver=false` não conclui o build. O comando global
`dotnet workload repair` informou que não existem workloads instalados para
reparar. O único desbloqueio seguro é uma instalação íntegra de SDK .NET 10
compatível com `global.json` (ou uma instalação equivalente apontada por
`DOTNET_ROOT`), seguida da reexecução dos portões de P35. Essa limitação
histórica foi removida após a instalação do SDK 10.0.405; a validação física
de procedure está registrada no status. Permanecem pendentes a integração
declarativa dos contratos, access/groups, exposures e métricas, além da
regressão completa com todos os serviços de referência configurados.
