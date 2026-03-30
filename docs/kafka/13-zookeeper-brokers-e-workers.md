# Zookeeper, Brokers e Workers

Este documento complementa o material visual (diagramas) e aprofunda três conceitos que costumam gerar dúvida: **Zookeeper**, **Brokers** e **Workers** (Connect Workers).


## O que é o Zookeeper?

O **Apache Zookeeper** é um serviço distribuído usado para **coordenação** em sistemas distribuídos. Ele oferece:

- **Armazenamento de configuração e metadados** (chave-valor em uma árvore)
- **Sincronização** entre nós (locks, barreiras)
- **Serviços de grupo** (quem está vivo, eleição de líder)

Ou seja: não é um banco de dados de aplicação; é a “memória compartilhada” e o “coordenador” do cluster.

### Por que o Kafka usava Zookeeper (no passado)?

Em versões antigas do Kafka, o Zookeeper era **obrigatório**. Ele era usado para:

1. **Metadados do cluster**
  - Lista de brokers ativos
  - Quais tópicos existem, quantas partições cada um tem, fator de replicação
  - Quem é o **líder** de cada partição e quem são os followers
2. **Coordenação**
  - **Controller**: um dos brokers tinha o papel de “controller” (eleito via Zookeeper). O controller decide qual broker vira líder de cada partição quando há falha ou rebalanceamento.
  - Eleição de líder de partição quando o líder cai
3. **Descoberta**
  - Producers e consumers descobriam “em qual broker está o líder da partição X” consultando metadados que, no fim, vinham do Zookeeper.
4. **Configuração**
  - Configurações de tópicos (retenção, compaction, etc.) podiam ser armazenadas no Zookeeper.

Resumindo: o Zookeeper era o **cérebro** do cluster para “quem é quem” e “quem manda em quê”; os brokers só armazenavam e serviam os dados.

### Por que NÃO usar Zookeeper hoje (e usar KRaft)?

- **Operação mais pesada**: você precisava manter **dois** sistemas distribuídos (Kafka + Zookeeper), cada um com réplicas, monitoramento e backup.
- **Limitações de escala**: o Zookeeper virava gargalo quando o número de partições/tópicos crescia muito.
- **Acoplamento**: a evolução do Kafka (mais partições, mais features) ficava amarrada às limitações do Zookeeper.

Com o **KRaft** (Kafka Raft), o próprio Kafka passa a gerenciar os metadados **dentro do cluster**, usando o protocolo **Raft** para consenso entre nós. Não há mais Zookeeper: alguns nós do cluster atuam como **controllers** (só metadados) e outros como **brokers** (dados + eventualmente controller). A documentação oficial recomenda **novos clusters já em KRaft** e a migração dos antigos para KRaft.

**Resumo**: Zookeeper = coordenador externo antigo; KRaft = coordenador interno, sem Zookeeper. Para aprendizado e simulação, basta saber que “hoje o Kafka pode rodar sem Zookeeper (KRaft)” e que “em diagramas antigos o Zookeeper aparece ao lado dos brokers”.

---

## O que é um Broker?

Um **broker** é um **servidor (processo) do Kafka** que faz parte do cluster. É nele que os dados dos tópicos ficam de fato.

### Funções principais


| Função                | Descrição                                                                                                                                       |
| --------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------- |
| **Armazenamento**     | Persiste as partições dos tópicos em disco (logs). Cada partição é um log append-only em um ou mais brokers.                                    |
| **Servir escritas**   | O **líder** de uma partição recebe todas as escritas dessa partição. O producer envia a mensagem ao broker que é líder da partição.             |
| **Servir leituras**   | Consumers leem do broker (líder ou, quando configurado, de réplicas) que possui a partição.                                                     |
| **Replicação**        | Cada broker pode ser líder de algumas partições e follower de outras. Os followers replicam os dados do líder.                                  |
| **Metadados (KRaft)** | No modo KRaft, alguns brokers são também **controllers**: gerenciam a lista de brokers, tópicos, partições e eleição de líderes, sem Zookeeper. |


No diagrama, “Kafka Broker 1, 2, 3” são exatamente esses servidores: o “cluster” é o conjunto de brokers (e, no KRaft, o quorum de controllers entre eles).

---

## O que são Workers (Connect Workers)?

**“Workers”** no ecossistema Kafka referem-se quase sempre aos **Connect Workers**: processos que rodam o **Kafka Connect**.

- Eles **não** armazenam as mensagens dos tópicos (quem armazena é o **broker**).
- Eles **executam** os **conectores** (Source e Sink): por exemplo, um conector que lê de um banco e escreve num tópico, ou que lê de um tópico e escreve em um data lake.
- Vários workers podem formar um **cluster de Connect**: as tarefas dos conectores são distribuídas entre os workers; se um worker cair, as tarefas podem ser reassumidas por outros.

Ou seja:

- **Broker** = servidor do **cluster Kafka** (dados dos tópicos +, no KRaft, possível papel de controller).
- **Worker** = servidor do **Kafka Connect** (rodando conectores que alimentam ou consomem do Kafka).

No diagrama, quando aparece “Connectors executados em Connect Workers”, está se falando desses processos que hospedam os conectores e se conectam aos brokers para produzir ou consumir.

---

## Resumo rápido


| Termo         | O que é                                              | Em uma frase                                                                                              |
| ------------- | ---------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| **Zookeeper** | Serviço externo de coordenação (metadados, eleição). | Era usado pelo Kafka para “quem é líder de quê”; hoje substituído pelo **KRaft** dentro do próprio Kafka. |
| **Broker**    | Servidor do cluster Kafka.                           | Onde as partições dos tópicos são armazenadas e servidas (leitura/escrita).                               |
| **Worker**    | Processo do Kafka Connect.                           | Onde rodam os conectores (source/sink) que integram o Kafka a sistemas externos.                          |


---

## Referências

- [KRaft — Apache Kafka](https://kafka.apache.org/documentation/#kraft)
- [Kafka Connect](https://kafka.apache.org/documentation/#connect)
- [Design — Replication](https://kafka.apache.org/documentation/#design_replication)

