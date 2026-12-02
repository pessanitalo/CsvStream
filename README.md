# CsvStream

Projeto de estudo de processamento de arquivos CSV grandes em .NET. A aplicação lê um CSV com milhões de linhas e grava os registros no PostgreSQL, comparando diferentes formas de fazer isso em termos de **tempo de execução** e **uso de memória**.

## Objetivo

Mostrar, com medições reais, a diferença entre três abordagens para ler um CSV grande:

| Modo | Como funciona | Problema / vantagem |
|------|---------------|---------------------|
| `naive` | Carrega o arquivo inteiro na memória (`File.ReadAllLines`) e só depois grava. | Simples, mas o pico de memória cresce com o tamanho do arquivo. Falha com pouca memória. |
| `stream` | Lê linha a linha e grava em lotes (padrão de 10.000 linhas). | Memória constante, independentemente do tamanho do arquivo. |
| `pipeline` | Um leitor produz lotes em um `BoundedChannel`; um ou mais gravadores consomem em paralelo. | Sobrepõe leitura e escrita. Com backpressure: o leitor espera quando os gravadores estão atrás. |

Além disso, o projeto demonstra:

- **Gravação com `COPY ... FROM STDIN (FORMAT BINARY)`** do Npgsql, mais rápida que `INSERT` linha a linha.
- **Checkpoint de importação** na tabela `import_checkpoints`: se a carga for interrompida, ela retoma da última linha gravada sem duplicar registros.
- **Testes de memória em containers** com limites de 256 MB, 512 MB e 1 GB, sem swap.
- **Benchmark de parser** com BenchmarkDotNet, comparando `Split`, um parser com `Span<char>` e CsvHelper.

## Resultados de referência

Medidos com 1.000.000 de linhas, gravando em `NullSink` (sem banco), nos containers de teste:

| Limite | naive | stream | pipeline |
|--------|-------|--------|----------|
| 256 MB | falha (exit 134) | ok, 1,21 s | ok, 1,73 s |
| 512 MB | falha (exit 134) | ok, 1,17 s | ok, 1,40 s |
| 1 GB | ok, 1,71 s | ok, 1,24 s | ok, 1,45 s |

- O `naive` chega a ~500 MB de pico; por isso só passa com 1 GB.
- `stream` e `pipeline` ficam em torno de 70 MB de pico.
- Exit 134 é o .NET abortando por `OutOfMemoryException`. Exit 137 seria o kernel matando o processo.

## Estrutura do repositório

```
src/FileProcessing.App/     Aplicação de console (menu interativo e CLI)
  Cli/                      Leitura dos argumentos de linha de comando
  Menu/                     Menu interativo (sem argumentos)
  Generation/               Gerador de CSV de teste (seed fixa)
  Parsing/                  Parser de linha com Span<char>
  Processing/               Modos naive, stream e pipeline
  Sinks/                    Destinos: null (contador) e PostgreSQL
  Metrics/                  Métricas e tabela de resultados
  Benchmarking/             Comparação dos três modos em processos filhos
benchmarks/FileProcessing.Benchmarks/   Benchmark do parser (BenchmarkDotNet)
images/                     Dockerfile, compose e script dos testes de memória
data/                       CSVs gerados (não versionados)
```

## Requisitos

- .NET 10 SDK
- PostgreSQL (opcional; só para os modos com `--sink postgres`). Pode ser um container Podman.
- Podman e podman-compose (opcional; só para os testes de memória)

## Como usar

### Compilar

```bash
dotnet build FileProcessing.sln -c Release
```

O executável fica em `src/FileProcessing.App/bin/Release/net10.0/FileProcessing.App.dll`. Nos exemplos abaixo, `APP` representa `dotnet src/FileProcessing.App/bin/Release/net10.0/FileProcessing.App.dll`.

### Menu interativo

Rode sem argumentos:

```bash
dotnet src/FileProcessing.App/bin/Release/net10.0/FileProcessing.App.dll
```

Opções: gerar massa de dados, carregar no banco, comparar modos e conferir o total gravado.

### 1. Gerar a massa de dados

```bash
APP generate --rows 1000000 --output data/customers.csv
```

- `--rows`: número de linhas (padrão 1.000.000, ~75 MB). Máximo de 3.000.000 pelo menu.
- Seed fixa: o mesmo `--rows` sempre gera o mesmo arquivo.

Colunas: `id, name, email, amount, date, status`.

### 2. Configurar o banco

A connection string não fica em arquivo. Defina na sessão:

```bash
export FP_CONNECTION_STRING='Host=localhost;Port=5432;Username=postgres;Password=<SENHA>;Database=dev'
```

Se não for definida, o padrão é `Host=localhost;Port=5432;Username=fp;Password=fp;Database=fp`. Também é possível passar `--connection "..."` em cada comando.

As tabelas `customers` e `import_checkpoints` são criadas automaticamente na primeira execução com `--sink postgres`.

### 3. Carregar no banco

```bash
APP stream --file data/customers.csv --sink postgres --reset
APP pipeline --file data/customers.csv --sink postgres --reset --writers 1
```

- `--reset`: apaga `customers` e `import_checkpoints` antes de carregar.
- Sem `--reset`: retoma do checkpoint.
- `--batch-size N`: tamanho do lote (padrão 10.000).
- `--writers N`: com 1 gravador, o checkpoint fica ligado e a retomada funciona. Com 2 ou mais, o checkpoint fica desligado.

Conferir a carga:

```bash
podman exec csvstream-postgres-dev psql -U postgres -d dev -tAc "select count(*) from customers"
```

Para 1.000.000 de linhas, o resultado esperado é `1000000`.

### 4. Comparar os modos

```bash
APP naive    --file data/customers.csv
APP stream   --file data/customers.csv
APP pipeline --file data/customers.csv --writers 2
APP benchmark --file data/customers.csv
```

- Sem `--sink`, ou com `--sink null`, o destino é um contador: mede só leitura e parse.
- `benchmark` roda os três modos em processos filhos e imprime uma tabela com linhas, tempo, linhas/s, pico de memória e memória alocada.
- **Atenção:** com `--sink postgres`, o benchmark apaga as tabelas antes de cada modo. Rode-o antes da carga, não depois.

### 5. Benchmark do parser

```bash
dotnet run -c Release --project benchmarks/FileProcessing.Benchmarks -- --filter "*ParserBenchmarks*"
```

Compara `Split`, o parser com `Span` e CsvHelper em 10.000 linhas em memória. Não usa banco. Os relatórios são gravados em `BenchmarkDotNet.Artifacts/`.

### 6. Teste de retomada

1. Carregue com `APP stream --file data/customers.csv --sink postgres --reset`.
2. Interrompa com Ctrl+C no meio da carga.
3. Rode de novo **sem** `--reset`.
4. O total final deve ser igual ao número de linhas do arquivo, sem duplicatas.

### 7. Teste de memória em container

Precisa de `data/customers.csv` gerado.

```bash
images/run-memory-tests.sh
```

O script faz o build da imagem e roda `benchmark` em três containers (`app-256m`, `app-512m`, `app-1g`), um de cada vez. A saída vai para `images/results/<data>.txt`.

Para rodar um limite só:

```bash
podman-compose -f images/compose.memory.yaml run --rm app-256m
```

Para gravar no banco do host, dentro do container use `host.containers.internal` em vez de `localhost`:

```bash
SINK=postgres FP_CONNECTION_STRING_CONTAINER='Host=host.containers.internal;Port=5432;Username=postgres;Password=<SENHA>;Database=dev' images/run-memory-tests.sh
```

**Atenção:** com `SINK=postgres` o benchmark apaga as tabelas.

Menu interativo no container:

```bash
podman run -it --rm -v ./data:/app/data fileprocessing-app:latest
```

## Ordem sugerida

1. `dotnet build FileProcessing.sln -c Release`
2. `APP generate --rows 1000000 --output data/customers.csv`
3. `APP benchmark --file data/customers.csv` (sem banco, antes da carga)
4. Benchmark do parser (sem banco)
5. `APP stream --file data/customers.csv --sink postgres --reset`
6. Conferir o `count` no banco
