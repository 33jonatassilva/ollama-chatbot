# Visão Geral do Apache Kafka

## O que é o Apache Kafka?

Apache Kafka é uma **plataforma de streaming de eventos distribuída** usada por milhares de empresas para pipelines de dados de alta performance, análise de streaming, integração de dados e aplicações de missão crítica. Kafka é open-source e foi originalmente desenvolvido no LinkedIn.

Site oficial: https://kafka.apache.org

## Por que usar Apache Kafka?

### Core Capabilities (Capacidades principais)

- **High Throughput**: Entrega mensagens com throughput limitado pela rede, usando um cluster de máquinas com latências tão baixas quanto 2ms
- **Scalable (Escalável)**: Escala clusters de produção para até mil brokers, trilhões de mensagens por dia, petabytes de dados e centenas de milhares de partições. Expanda e contraia elasticamente armazenamento e processamento
- **Permanent Storage (Armazenamento permanente)**: Armazene streams de dados com segurança em um cluster distribuído, durável e tolerante a falhas
- **High Availability (Alta disponibilidade)**: Distribua clusters eficientemente entre zonas de disponibilidade ou conecte clusters separados entre regiões geográficas

## Ecossistema Kafka

O ecossistema Kafka inclui várias ferramentas e componentes:

- **Kafka Connect**: Framework para integração com sistemas externos (bancos, sistemas de arquivos, etc.)
- **Kafka Streams**: Biblioteca para processamento de streams em Java/Scala
- **ksqlDB**: Banco de dados para processamento de streams com SQL
- **Schema Registry**: Gerenciamento centralizado de schemas Avro/JSON/Protobuf
- **Kafka REST Proxy**: API REST para interação com o cluster

## Empresas que usam Kafka

Kafka é usado em produção por empresas como:
- **LinkedIn** (criador original)
- **Uber**
- **Netflix**
- **Airbnb**
- **Spotify**
- Milhares de outras empresas Fortune 500

## Conceitos Fundamentais

### Topics (Tópicos)

Um **tópico** é uma categoria ou nome de feed para o qual registros são publicados. Tópicos no Kafka são sempre multi-subscriber: um tópico pode ter zero, um ou muitos consumers que assinam os dados escritos nele.

Para cada tópico, o cluster Kafka mantém um log particionado. Cada partição é uma sequência ordenada e imutável de registros que é continuamente anexada (append-only).

### Partitions (Partições)

Cada tópico é dividido em **partições**. Cada partição:
- É uma sequência ordenada e imutável de mensagens
- Cada mensagem recebe um **offset** sequencial
- Permite paralelismo na leitura e escrita
- Mensagens com a mesma **key** vão para a mesma partição

Exemplo visual de partições:
```
Topic com 3 partições:

Partição 0: [0][1][2][3][4][5][6]...
Partição 1: [0][1][2][3][4]...
Partição 2: [0][1][2][3][4][5][6][7][8]...

← writes (appends)    reads →
```

### Offsets

O **offset** é um identificador único sequencial para cada mensagem dentro de uma partição:
- Offsets são atribuídos pelo Kafka no momento da escrita
- Consumers rastreiam seu progresso pelo offset
- Permite replay de mensagens a partir de qualquer ponto

### Distributed Partitions (Partições Distribuídas)

As partições de um tópico são distribuídas entre os brokers do cluster:
- Cada broker armazena uma ou mais partições
- Isso permite escalar horizontalmente
- A distribuição é gerenciada automaticamente pelo Kafka

### Replication Factor (Fator de Replicação)

Para tolerância a falhas, cada partição pode ser replicada:
- **Fator 1**: Sem replicação (não recomendado para produção)
- **Fator 2**: Uma cópia adicional
- **Fator 3**: Duas cópias adicionais (recomendado para produção)

Cada partição tem:
- **Leader**: Recebe todas as leituras e escritas
- **Followers (ISR)**: Mantêm cópias sincronizadas dos dados

## Arquitetura

### Brokers

Um **broker** é um servidor Kafka que:
- Armazena dados de partições
- Atende requisições de producers e consumers
- Gerencia replicação de dados
- Cada broker é identificado por um ID único

Em um cluster típico:
- Múltiplos brokers trabalham juntos
- Cada broker pode ser leader de algumas partições e follower de outras
- Um broker pode hospedar centenas de milhares de partições

### Partition Leadership

Para cada partição:
- Um broker é o **leader**
- Outros brokers são **followers** (ISR - In-Sync Replicas)
- Todas as leituras e escritas passam pelo leader
- Se o leader falha, um follower assume automaticamente

## Producers

**Producers** são clientes que publicam mensagens em tópicos:

- Enviam diretamente para o broker leader da partição
- Escolhem a partição (round-robin, por key, ou custom)
- Podem enviar em modo síncrono ou assíncrono
- Suportam batching para maior throughput
- Podem requerer acknowledgments (acks=0, acks=1, acks=all)

### Message Keys

A **key** de uma mensagem determina a partição de destino:
- `key = null`: Round-robin entre partições
- `key != null`: Hash da key determina a partição
- Mensagens com mesma key sempre vão para mesma partição (ordenação garantida)

### Acknowledgments

Níveis de confirmação do producer:
- **acks=0**: Fire and forget (sem confirmação)
- **acks=1**: Leader confirmou recebimento
- **acks=all (-1)**: Leader e todos os ISRs confirmaram (mais seguro)

## Consumers

**Consumers** são clientes que leem mensagens dos tópicos:

- Fazem pull de mensagens (não push)
- Rastreiam progresso através de offsets
- Podem ler de múltiplas partições
- Controlam a velocidade de consumo

### Consumer Groups

Um **consumer group** é um conjunto de consumers que trabalham juntos:

- Cada partição é lida por apenas um consumer do grupo
- Permite processar mensagens em paralelo
- Se um consumer falha, suas partições são redistribuídas
- Múltiplos grupos podem ler o mesmo tópico independentemente

Balanceamento em um grupo:
```
Topic com 4 partições, Consumer Group com 3 consumers:

Consumer 1 → Partição 0, Partição 1
Consumer 2 → Partição 2
Consumer 3 → Partição 3
```

### Consumer Rebalancing

Quando consumers entram ou saem de um grupo:
1. O Kafka detecta a mudança
2. Inicia um processo de rebalancing
3. Redistribui partições entre consumers ativos
4. Consumers retomam do último offset commitado

## Segurança

O Kafka suporta várias camadas de segurança:

### Encryption (Criptografia)

- **In-flight**: TLS/SSL para dados em trânsito entre clientes e brokers
- **At-rest**: Criptografia de dados em disco (gerenciada externamente)

### Authentication (Autenticação)

Protocolos suportados:
- **SSL/TLS**: Certificados de cliente
- **SASL/GSSAPI (Kerberos)**: Integração com Active Directory
- **SASL/PLAIN**: Usuário e senha simples
- **SASL/SCRAM**: Mecanismo de desafio-resposta

### Authorization (Autorização)

- **ACLs (Access Control Lists)**: Controle granular de permissões
- Permissões por tópico, grupo, cluster
- Operações: Read, Write, Create, Delete, Alter, Describe

## Kafka Connect

Framework para integração de dados:

### Source Connectors

Importam dados de sistemas externos para o Kafka:
- Bancos de dados (MySQL, PostgreSQL, Oracle)
- Sistemas de arquivos (HDFS, S3)
- APIs e aplicações

### Sink Connectors

Exportam dados do Kafka para sistemas externos:
- Data warehouses (BigQuery, Snowflake)
- Search engines (Elasticsearch)
- Bancos NoSQL (MongoDB, Cassandra)

## Kafka REST Proxy

API REST para interação com Kafka:
- Útil quando clientes nativos não estão disponíveis
- Permite produzir e consumir mensagens via HTTP
- Suporta JSON, Avro e outros formatos

## Data Compatibility

### Schema Registry

Gerenciamento centralizado de schemas:
- Armazena e versiona schemas
- Suporta Avro, JSON Schema, Protobuf
- Garante compatibilidade entre versões

### Schema Evolution

Estratégias de evolução:
- **Backward**: Novos consumers podem ler dados antigos
- **Forward**: Antigos consumers podem ler dados novos
- **Full**: Ambas as direções

## Kafka Streams

Biblioteca para processamento de streams:
- Processamento stateless e stateful
- Agregações, joins, windowing
- Exatamente-uma-vez (exactly-once) semântica
- Integração com State Stores

## Confluent ksqlDB

Banco de dados para streaming com SQL:
- Queries contínuas em streams de dados
- Materialização de views
- Joins entre streams e tabelas
- Funções de agregação e windowing

```sql
-- Exemplo de query ksqlDB
CREATE STREAM pageviews_enriched AS
SELECT users.userid, pageid, regionid
FROM pageviews
LEFT JOIN users ON pageviews.userid = users.userid;
```

## Referências

- [Apache Kafka Documentation](https://kafka.apache.org/documentation/)
- [Confluent Documentation](https://docs.confluent.io/)
- [Kafka: The Definitive Guide](https://www.confluent.io/resources/kafka-the-definitive-guide/)
