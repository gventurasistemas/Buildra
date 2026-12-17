# P41.14 — SDK e adapters extensíveis

`PluginRegistry` agora oferece `RegisterPlugin`, uma operação explicitamente
opt-in que valida descriptor/versionamento por meio de `PluginDescriptor`,
registra adapters pelo contrato `IPluginRegistry` e desfaz o descriptor se o
registro falhar. O registry mantém descriptors imutáveis e rejeita nomes de
plugin duplicados. Não há descoberta automática de assemblies nem execução de
código não confiável.

Evidência: `PackageResolverTests` passou 8/8, incluindo plugin fake versionado,
registro explícito, adapter registrado e rejeição de duplicata; build Release
passou 0 avisos e 0 erros. `AdapterRegistryTests` permanece 4/4, cobrindo
factory adicional e capabilities sem branches concretos no host.

`PluginHost.CreateAdapterRegistry` agora compõe os adapters built-in com os
adapters registrados por plugins fornecidos explicitamente ao host. O teste
`CliHostComposesExplicitPluginAdapterWithoutAutomaticDiscovery` confirma que
um adapter fake é criado sem qualquer branch concreto no CLI/Engine. O host
continua exigindo as interfaces de capability e falha explicitamente quando
seed, snapshot ou freshness não estão disponíveis.

Build Release passou 0/0; `AdapterRegistryTests` 3/3 e `PackageResolverTests`
8/8. P41.14 está concluída e P41.15 passa a ser a única etapa ativa.
