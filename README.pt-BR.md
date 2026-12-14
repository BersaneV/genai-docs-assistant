# GenAI Docs Assistant

[English](README.md) · [Playground](https://bersanev.github.io/playground/) · [Estudo de caso](https://bersanev.github.io/projects/genai-docs-assistant/)

Faça perguntas sobre documentos e confira os trechos usados em cada resposta. A aplicação usa .NET 8, Angular e SQLite. Roda localmente com busca determinística ou com modelos do Ollama.

![Pergunta e fontes na interface](docs/screenshots/ask.png)

## Primeira consulta

Com Docker e o plugin Compose, execute na raiz do repositório.

```sh
docker compose up -d --build --wait
```

Abra [localhost:8080](http://localhost:8080), selecione **Ask** e pergunte “What is an error budget?”. O modo padrão extrai frases dos oito documentos de exemplo sem baixar um LLM. Em **Evaluation**, compare os resultados gravados ou avalie o índice da instância. Para encerrar sem apagar o volume, execute `docker compose down`.

O playground reproduz 22 perguntas gravadas. Para usar documentos próprios, rode a aplicação local. O serviço não tem autenticação.

## Busca e avaliação

A busca vetorial é o padrão. A híbrida combina similaridade de cosseno e cobertura lexical. Uma terceira estratégia prioriza documentos distintos. O [guia de desenvolvimento](DEVELOPMENT.md) explica a execução sem Docker e o uso do Ollama.

Comparei nove configurações em dez documentos. Calibrei os limites com 36 perguntas e avaliei outras 64. A busca híbrida com Qwen3 colocou o documento esperado em primeiro lugar em 53 das 54 perguntas respondíveis e recusou as dez fora do escopo. A diversificação não melhorou os indicadores agregados.

Em 12 perguntas de um recorte adicional, o Granite apresentou o fato esperado e a fonte correta em 11 casos. Uma pergunta sobre empréstimos ficou sem contexto. A amostra foi criada para o projeto e já tinha sido usada em experimentos anteriores.

[Resultados e reprodução](data/extended/RETRIEVAL.md) · [Respostas](data/extended/citations.json) · [Arquitetura](docs/ARCHITECTURE.md) · [Experimento original](docs/EVALUATION.md)

## Desenvolvimento

O projeto inclui 222 testes .NET e 38 do frontend. A [CI](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml) também verifica a composição Docker. O índice é percorrido em memória e deve ser reconstruído ao trocar de modelo. Consulte as [limitações](DEVELOPMENT.md#known-limitations), o [processo com agentes](docs/PROCESS.md) e o [guia de contribuição](CONTRIBUTING.md).

[Licença MIT](LICENSE)
