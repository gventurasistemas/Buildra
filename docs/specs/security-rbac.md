# Segurança e RBAC (P32)

## Controles implementados

A API exige identidade para os endpoints de projetos e runs. O guard aplica escopo por `projectId`, responde 401 sem identidade e 403 para acesso fora do escopo, registrando uma entrada de auditoria sem payload ou segredo. `EnvironmentSecretProvider` aceita apenas nomes de variável seguros e não expõe valores em respostas, OpenAPI ou auditoria.

## Threat model resumido

- Acesso direto a projeto alheio: bloqueado pelo escopo de projeto e teste negativo.
- Exfiltração de secret por API/auditoria: o provider não serializa valores e endpoints não aceitam configuração de conexão.
- Replay de runs: chave de idempotência já é única.
- Identidade forjada por header: risco conhecido; os headers são somente transporte de teste/desenvolvimento e não constituem OIDC.

Para produção, é obrigatório configurar autenticação OIDC/JWT validada por issuer, audience, assinatura e expiração antes de expor o host.

O host registra JWT bearer com `Authentication:Oidc:Authority` e `Authentication:Oidc:Audience`, exige metadados HTTPS e valida issuer/audience quando configurados. A operação deve fornecer ambos em produção; testes locais continuam isolados do IdP.

`ApiSecurity` constrói o principal de produção a partir das claims JWT `sub`, `role` e `projects`. Os cabeçalhos `X-DataBuildra-*` existem apenas como mock explícito de `Development` para testes locais e são recusados fora desse ambiente. O JWT bearer desativa o mapeamento legado de claims (`MapInboundClaims = false`) para preservar os nomes OIDC `sub` e `realm_access` usados pelo guard.

O host chama explicitamente `AuthenticateAsync` quando recebe um cabeçalho Bearer antes de executar `ApiSecurity`, garantindo que o principal JWT seja materializado mesmo em endpoints minimal API sem metadata `[Authorize]`. Falha de validação deixa o principal anônimo e resulta em 401; não há fallback para mock fora de `Development`.

A UI implementa Authorization Code com PKCE nativamente em `src/DataBuildra.Web/src/app/auth.ts` e anexa o token via interceptor Bearer. A configuração pública é fornecida por `window.__databuildraOidc = { authority, clientId }`; ela não contém client secret. O realm local permite redirects e origens de `http://localhost:4200`, `http://localhost:4300` e `http://127.0.0.1:4300`.

O E2E local de P33 comprovou no navegador o redirect para o Keycloak, login do usuário sintético, retorno com `code`/PKCE, troca pelo access token, chamada Bearer autenticada e criação/leitura de projeto pela UI. Um teste HTTP adicional assina um JWT com issuer, audience, `sub` e role Keycloak e comprova acesso à rota protegida. Renovação automática do token não foi implementada e não deve ser inferida dessa evidência.

## IdP local descartável

`docker compose -f docker-compose.keycloak.yml up -d` inicia Keycloak de desenvolvimento com realm `databuildra-dev` e client público `databuildra-api`, na porta local 8180. Configure a API em ambiente `Development` com `Authority=http://localhost:8180/realms/databuildra-dev` e `Audience=databuildra-api`. HTTPS de metadata permanece obrigatório fora de `Development`. O usuário e senha no JSON são sintéticos, exclusivos de desenvolvimento e nunca podem ser promovidos.
