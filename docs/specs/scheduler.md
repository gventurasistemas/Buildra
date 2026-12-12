# Scheduler (P31)

O scheduler recebe `TimeProvider`, agenda cron de cinco campos (minuto/hora e curingas para dia), timezone IANA/Windows resolvido por `TimeZoneInfo`, políticas de misfire `Skip`/`FireOnce`, no-overlap por identificador, histórico em memória e retries limitados. Horários são avaliados em UTC e convertidos para a timezone, evitando dependência do relógio de sistema nos testes.

O escopo atual não persiste agendas/histórico nem executa polling como serviço; essa composição deverá usar o worker persistente.
