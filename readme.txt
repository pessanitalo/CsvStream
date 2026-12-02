FileProcessing - guia rapido
============================

Projeto console .NET 10 que le CSV grande (milhoes de linhas) com memoria constante,
em streaming, e grava no PostgreSQL com COPY binario.

Compilar
--------
dotnet build FileProcessing.sln -c Release

O executavel fica em:
src/FileProcessing.App/bin/Release/net10.0/FileProcessing.App.dll

Abreviacao usada abaixo:
APP=dotnet src/FileProcessing.App/bin/Release/net10.0/FileProcessing.App.dll

Menu interativo: rode o app SEM argumentos ($APP) e escolha as opcoes pelo numero
(gerar massa, carregar no banco, comparar modos, conferir total no banco).
Com argumentos, o app executa o comando direto (secoes abaixo).


1. Gerar a massa de dados
-------------------------
$APP generate --rows 2000000 --output data/customers.csv

- --rows: quantidade de linhas (padrao 1.000.000, ~75 MB)
- --output: caminho do arquivo
- Seed fixa: o mesmo --rows sempre gera o mesmo arquivo.


2. Banco de dados (PostgreSQL)
------------------------------
O banco sobe com Podman (container csvstream-postgres-dev, porta 5432).
A connection string NAO fica em arquivo. Defina na sessao:

export FP_CONNECTION_STRING='Host=localhost;Port=5432;Username=postgres;Password=<SENHA>;Database=dev'

Se nao definir, o padrao e Host=localhost;Port=5432;Username=fp;Password=fp;Database=fp.
Tambem e possivel passar --connection "..." em cada comando.

O app cria as tabelas sozinho na primeira execucao com --sink postgres:
- customers (id, name, email, amount, date, status)
- import_checkpoints (file_name, last_line, updated_at)


3. Ler o CSV e inserir no banco
-------------------------------
Carga recomendada (streaming, lotes de 10.000 linhas):

$APP stream --file data/customers.csv --sink postgres --reset

- --reset: apaga customers e import_checkpoints antes de carregar.
- Sem --reset: retoma de onde parou (checkpoint). Nao duplica linhas.
- --batch-size N: tamanho do lote (padrao 10000).

Carga com leitor e gravador em paralelo:

$APP pipeline --file data/customers.csv --sink postgres --reset --writers 1

- --writers 1: checkpoint ligado (retomada funciona).
- --writers 2 ou mais: checkpoint desligado (sem retomada).

Verificar a carga:

podman exec csvstream-postgres-dev psql -U postgres -d dev -tAc "select count(*) from customers"

Para 1.000.000 de linhas, o resultado esperado e 1000000.


4. Tipos de teste
-----------------
A) Modos de processamento (um por vez)
   $APP naive    --file data/customers.csv [--sink postgres]
       Le tudo na memoria (ReadAllLines). Serve de contraste; falha com pouca memoria.
   $APP stream   --file data/customers.csv [--sink postgres]
       Le linha a linha e grava em lotes.
   $APP pipeline --file data/customers.csv [--sink postgres] [--writers N]
       Leitor produtor + BoundedChannel + N gravadores.

   Sem --sink (ou --sink null) o destino e um contador: mede so leitura e parse.
   Com --sink postgres grava de verdade no banco.

B) Comparacao dos tres modos
   $APP benchmark --file data/customers.csv
       Roda naive, stream e pipeline, cada um em processo filho, e imprime a tabela
       (linhas, tempo, linhas/s, pico de memoria, memoria alocada).
   ATENCAO: com --sink postgres o benchmark apaga as tabelas antes de cada modo.
   Rode antes da carga, nao depois.

C) Benchmark de parser (BenchmarkDotNet)
   dotnet run -c Release --project benchmarks/FileProcessing.Benchmarks -- --filter "*ParserBenchmarks*"
       Compara Split, parser com Span e CsvHelper em 10.000 linhas em memoria.
       Nao usa banco: pode rodar a qualquer momento.
       Resultados ficam em benchmarks/FileProcessing.Benchmarks/BenchmarkDotNet.Artifacts/

D) Teste de retomada
   1. Carregue com $APP stream --file data/customers.csv --sink postgres --reset
   2. Interrompa com Ctrl+C no meio da carga.
   3. Rode de novo SEM --reset. A carga continua do checkpoint e o total final
      deve ser igual ao numero de linhas do arquivo, sem duplicatas.

E) Teste de memoria em container (256m, 512m e 1g)
   Arquivos em images/: Dockerfile, compose.memory.yaml e run-memory-tests.sh.
   Precisa de data/customers.csv gerado (secao 1).

   images/run-memory-tests.sh

       Faz o build da imagem e roda o benchmark (naive, stream, pipeline) em tres
       containers, um de cada vez: app-256m, app-512m e app-1g. O swap fica desligado
       (memswap_limit igual a mem_limit). A saida e salva em images/results/<data>.txt

   Para rodar so um limite:
   podman-compose -f images/compose.memory.yaml run --rm app-256m

   Com banco (ATENCAO: apaga as tabelas):
   SINK=postgres FP_CONNECTION_STRING_CONTAINER='Host=host.containers.internal;Port=5432;Username=postgres;Password=<SENHA>;Database=dev' images/run-memory-tests.sh

   Dentro do container o banco do host e host.containers.internal, nao localhost.

   Menu interativo no container:
   podman run -it --rm -v ./data:/app/data fileprocessing-app:latest

   Resultado com 1.000.000 de linhas (sink null):
       limite   naive            stream          pipeline
       256m     falha (exit 134) ok, 1.21 s      ok, 1.73 s
       512m     falha (exit 134) ok, 1.17 s      ok, 1.40 s
       1g       ok, 1.71 s       ok, 1.24 s      ok, 1.45 s
   O naive usa ~500 MB de pico, por isso so passa com 1g. stream e pipeline ficam em ~70 MB.
   Obs.: exit 134 e o .NET abortando por falta de memoria (OutOfMemoryException);
   exit 137 seria o kernel matando o processo.


5. Ordem sugerida
-----------------
1. dotnet build FileProcessing.sln -c Release
2. $APP generate --rows 1000000 --output data/customers.csv
3. $APP benchmark --file data/customers.csv           (sem banco, antes de carregar)
4. dotnet run ... ParserBenchmarks                    (sem banco)
5. $APP stream --file data/customers.csv --sink postgres --reset
6. Conferir o count no banco.
