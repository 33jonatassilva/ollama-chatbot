# Documentação Apache Kafka — Aprendizado

Documentação em português baseada na [documentação oficial do Apache Kafka](https://kafka.apache.org/documentation/), organizada para estudo progressivo.

## Ordem sugerida de leitura

Siga a numeração para construir o conhecimento do zero até operações e monitoramento:

| # | Arquivo | Assunto |
|---|---------|---------|
| 1 | [01-introducao.md](01-introducao.md) | O que é event streaming e o que é o Kafka |
| 2 | [02-conceitos-e-terminologia.md](02-conceitos-e-terminologia.md) | Eventos, producers, consumers, topics, partições, replicação |
| 3 | [03-apis-do-kafka.md](03-apis-do-kafka.md) | Producer, Consumer, Streams, Connect, Admin e Share Consumer API |
| 4 | [04-design-e-arquitetura.md](04-design-e-arquitetura.md) | Persistência, eficiência, push vs pull |
| 5 | [05-semanticas-de-entrega.md](05-semanticas-de-entrega.md) | At-least-once, at-most-once, exactly-once e transações |
| 6 | [06-replicacao-e-confiability.md](06-replicacao-e-confiability.md) | Líder, followers, ISR, quorum, disponibilidade |
| 7 | [07-consumer-groups-e-share-consumer.md](07-consumer-groups-e-share-consumer.md) | Consumer groups, rebalance e Share Consumer |
| 8 | [08-log-compaction-e-quotas.md](08-log-compaction-e-quotas.md) | Log compaction e quotas |
| 9 | [09-kafka-connect.md](09-kafka-connect.md) | Integração com sistemas externos (source/sink) |
| 10 | [10-kafka-streams.md](10-kafka-streams.md) | Processamento de streams (KStream, KTable) |
| 11 | [11-quickstart.md](11-quickstart.md) | Passo a passo para subir Kafka e testar |
| 12 | [12-operacoes-e-monitoramento.md](12-operacoes-e-monitoramento.md) | Operações, KRaft, monitoramento |
| 13 | [13-zookeeper-brokers-e-workers.md](13-zookeeper-brokers-e-workers.md) | Zookeeper, brokers, Connect Workers (complemento ao diagrama) |

## Referências

- [Documentação oficial — Apache Kafka](https://kafka.apache.org/documentation/)
- [Quick Start oficial](https://kafka.apache.org/quickstart)
- [Introdução (site Kafka)](https://kafka.apache.org/intro)
