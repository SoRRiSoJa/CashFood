# Fonte da ERS

O PDF em `docs/ers` é gerado a partir desta pasta.

| Arquivo | Conteúdo |
|---|---|
| `texto.py` | Texto dos capítulos, histórico de revisões, figuras e telas |
| `casos.py` | Casos de uso. Novos entram no fim, para não mudar a numeração |
| `regras.py` | Regras de negócio, requisitos não funcionais e requisitos funcionais |
| `gera.py` | Monta o HTML, os diagramas e o dicionário de dados. A versão e a data da capa ficam aqui |
| `ers.css` | Aparência. A versão do rodapé fica aqui |
| `telas/` | Imagens do capítulo 5, com dados fictícios |
| `colunas.txt`, `regras.txt` | Estrutura do banco usada no dicionário |

## Gerar o PDF

Precisa de Linux com Python 3, Node 22 ou mais novo, Graphviz (`dot`), Poppler (`pdftotext`), curl e Google Chrome.

```bash
docs/ers/fonte/gerar.sh
```

O resultado fica em `docs/ers/fonte/saida/ers.pdf`, que o git ignora. Confira e copie para `docs/ers/ERS-CashFood-<versão>.pdf`.

O Chrome do Flatpak é o padrão. Para usar outro, ou um Node fora do PATH: `CHROME=google-chrome NODE=/caminho/node docs/ers/fonte/gerar.sh`.

## Atualizar o dicionário

Depois de uma migration que mude tabelas, com o sistema no ar:

```bash
cd docs/ers/fonte
for t in colunas regras; do docker exec -i cashfood-db-1 psql -U cashfood -d cashfood -At < $t.sql > $t.txt; done
```

Tabela nova precisa de uma descrição no apêndice C de `texto.py`; sem ela, a geração para e mostra o nome que falta.
