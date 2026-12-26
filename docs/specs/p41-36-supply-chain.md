# P41.36 — distribuição e supply chain

## Evidências locais

- Dependências NuGet são centralizadas em `Directory.Packages.props`; 29
  projetos possuem `packages.lock.json` gerado por `RestorePackagesWithLockFile=true`.
  O front-end `DataBuildra.Web` possui adicionalmente um `package-lock.json`;
  são 30 lockfiles de dependência no total, em dois ecossistemas distintos.
  `dotnet restore DataBuildra.slnx -p:RestoreLockedMode=true
  --ignore-failed-sources` passou.
- `dotnet list DataBuildra.slnx package --include-transitive --vulnerable
  --format json` não retornou advisory; a saída JSON é preservada como parte do
  log do ensaio. Isso não substitui monitoramento contínuo de CVEs.
- CycloneDX 5.1.0 gerou SBOM JSON de 129 pacotes em
  `target/performance/p41-36/sbom/DataBuildra-p41-36`.
- SHA-256 dos artefatos publicados (CLI FDD e SBOM) está em
  `target/performance/p41-36/hashes.txt`, associado ao commit/árvore por este
  relatório. Não houve assinatura externa nem publicação.
- Rollback local foi exercitado copiando `previous` para `current`, corrompendo
  um DLL e restaurando-o; `rollback/result.json` registra hashes antes/depois
  iguais (`rollback_ok=true`).

## Política e limites

O artefato recomendado é FDD ou R2R produzido da árvore limpa com lockfile;
single-file/self-contained é opcional. Imagens Docker usam tags explícitas,
healthchecks e non-root conforme P41.29. Assinatura/proveniência criptográfica
externa permanece **NO-GO** porque não há chave/serviço autorizado neste
ambiente; nenhum hash é apresentado como assinatura. A publicação deve parar se
o lockfile divergir, surgir advisory sem exceção aprovada ou o rollback falhar.
