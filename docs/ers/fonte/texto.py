HIST='''<section class="hist"><h2 class="semnum">Histórico de revisões</h2><table><thead><tr><th style="width:14%">Versão</th><th style="width:22%">Data</th><th>Descrição</th></tr></thead><tbody>
<tr><td>1.0</td><td>2º semestre de 2017</td><td>ERS do ERP CashFood, para a versão em JavaFX.</td></tr>
<tr><td>2.0</td><td>24/12/2026</td><td>Reescrita completa para o novo CashFood em .NET 11, com acesso pelo navegador. Inclui a entrada por XML da NF-e, 11 requisitos novos, regras de negócio, requisitos não funcionais, modelo de dados revisto e telas reais.</td></tr>
<tr><td>2.1</td><td>25/12/2026</td><td>Consulta de NF-e na SEFAZ com certificado digital (RF_F39 e RF_B11, UC32 e UC34) e conciliação bancária por arquivo OFX (RF_F27, UC33), que deixa de ser adiada. Cinco regras de negócio novas, modelo de dados, telas e verificação atualizados.</td></tr>
<tr><td>2.2</td><td>25/12/2026</td><td>Painel de indicadores na tela Hoje (RF_S9, UC35), no lugar do resumo do dia: vendas, salão, caixa, clientes, cozinha, estoque e financeiro, em três períodos. Definição de cada indicador, consulta a dez sistemas do mercado e cinco regras de negócio novas (RN24 a RN28).</td></tr>
<tr><td>2.3</td><td>25/12/2026</td><td>Controle de entregas: pedido, saída e conclusão (RF_F22 a RF_F24, que deixam de ser adiados), entregadores no mapa em tempo real, turno com localização, acerto, link para o cliente (RF_F40 a RF_F43, RF_B12, RF_B13) e indicadores de entrega (RF_S11). Casos de uso UC36 a UC43 e regras RN29 a RN36. Novo nível de acesso Entregador. Toda comunicação HTTP passa a usar contratos Refit (RNF16). Adequação à LGPD: aviso de privacidade, exportação e eliminação de dados, prazos de guarda e menos dados coletados (RF_F44, RF_F45, UC44, RN37 a RN40, RNF17).</td></tr></tbody></table>
<div class="nota"><p><b>Como ler este documento.</b> Os códigos RF_B, RF_F e RF_S são os mesmos de 2017, para permitir a comparação. Requisitos novos continuam a numeração. Cada requisito tem uma situação: <span class="st Atendido">Atendido</span> (existia em 2017 e está no sistema), <span class="st Novo">Novo</span> (acrescentado nesta versão) ou <span class="st Adiado">Adiado</span> (não faz parte da entrega).</p></div></section>'''
# ===== 1
h(1,'1','Introdução')
h(2,'1.1','Objetivo')
p('Este documento especifica o CashFood, sistema de gestão para restaurantes e lanchonetes. Ele descreve o que o sistema faz, para quem, sob quais regras e com quais limites, tomando como referência a versão entregue em dezembro de 2026.','Serve de acordo entre cliente, analistas e desenvolvedores sobre o funcionamento do produto, e de base para manutenção, testes e evolução.')
h(2,'1.2','Escopo')
p('O CashFood reúne em um só sistema, acessado pelo navegador, a operação e a gestão de um estabelecimento de alimentação:')
ul(['<b>Salão:</b> mapa de mesas, comandas, combos, transferências, pagamentos parciais e fechamento.','<b>Entregas:</b> pedidos por telefone, mapa com os entregadores em tempo real, código de confirmação, link para o cliente e acerto.','<b>Caixa:</b> abertura e fechamento de turno, sangria, suprimento e conferência.','<b>Cozinha:</b> fichas técnicas com custo e margem, pré-preparos, produção e combos.','<b>Estoque:</b> baixa automática pela composição do que é vendido, custo médio, ajustes e histórico.','<b>Compras:</b> entrada de notas por digitação, pela leitura do XML da NF-e ou pela busca da nota na SEFAZ.','<b>Financeiro:</b> contas a pagar e a receber, com parcelas, taxas de cartão, saldo por conta e conciliação com o extrato do banco.','<b>Indicadores e relatórios:</b> painel com os principais indicadores de cada área, faturamento, ranking de produtos, fluxo de caixa e clientes por bairro.','<b>Cadastros e acesso:</b> pessoas, produtos, mesas, formas de pagamento e usuários com níveis de acesso.'])
p('Não fazem parte desta entrega a emissão de cupom fiscal e a integração com máquinas de cartão. A seção 2.5 detalha esses itens.')
h(2,'1.3','Definições, siglas e abreviações')
tab(['Termo','Significado'],[
('API','Interface pela qual as telas conversam com as regras e os dados do sistema.'),('Certificado A1','Certificado digital em arquivo, com validade de um ano, que identifica a empresa na SEFAZ.'),('Chave de acesso','As 44 posições que identificam uma NF-e, impressas no DANFE.'),('Ciência da Operação','Registro, na SEFAZ, de que a empresa sabe que uma nota foi emitida para ela. Libera o XML completo.'),('CMV','Custo da mercadoria vendida, em porcentagem do preço de venda.'),('Combo','Produto vendido por preço único, composto por etapas com opções.'),('Comanda','Lista do que foi consumido em uma mesa.'),('Conciliação','Conferência do extrato do banco com os lançamentos do sistema.'),('DANFE','Versão impressa da NF-e.'),('Engenharia de cardápio','Classificação dos produtos pelo quanto vendem e pelo quanto rendem.'),('ERS','Especificação de Requisitos de Software.'),('Fator de correção','Peso bruto dividido pelo peso limpo de um ingrediente. Compensa a perda na limpeza.'),('Ficha técnica','Receita padronizada de um prato ou pré-preparo, com ingredientes, quantidades e rendimento.'),('Giro de mesas','Quantas vezes cada mesa foi usada em um dia.'),('Margem bruta','Faturamento menos o custo da mercadoria vendida.'),('NF-e','Nota fiscal eletrônica, distribuída como arquivo XML.'),('NSU','Número sequencial de cada documento na fila que a SEFAZ mantém por CNPJ.'),('OFX','Formato de arquivo de extrato oferecido pelos bancos.'),('Permanência','Tempo entre a abertura e o fechamento de uma mesa.'),('Pré-preparo','Item produzido pela cozinha e guardado para uso posterior, como molhos e arroz cozido.'),('Rendimento','Quantidade que uma receita produz, na unidade do produto.'),('RF_B, RF_F, RF_S','Requisito funcional básico (cadastros), fundamental (operações) e de saída (relatórios).'),('RN, RNF, UC','Regra de negócio, requisito não funcional e caso de uso.'),('Sangria e suprimento','Retirada e reforço de dinheiro na gaveta do caixa.'),('SEFAZ','Secretaria da Fazenda. Neste documento, os serviços nacionais da NF-e.'),('Título','Uma conta a pagar ou a receber.'),('Turno','Período entre a abertura e o fechamento do caixa.')],larg=[24,76])
h(2,'1.4','Referências')
tab(['Nº','Documento','Origem'],[('1','ERS ERP CF – ERP CashFood, 2º semestre de 2017','Versão anterior deste documento'),('2','Código da versão original em JavaFX','github.com/SoRRiSoJa/FxCashFood'),('3','Código e documentação técnica do CashFood','github.com/SoRRiSoJa/CashFood'),('4','Leiaute da NF-e, modelo 55, versão 4.00','Portal da Nota Fiscal Eletrônica'),('5','Nota Técnica 2014.002, versão 1.40, julho de 2026: distribuição de documentos fiscais','Portal da Nota Fiscal Eletrônica'),('6','Open Financial Exchange (OFX), versões 1.x e 2.x','Financial Data Exchange'),('7','Kasavana, M. L.; Smith, D. I. <i>Menu Engineering</i>, 1982: popularidade e margem dos produtos do cardápio','Método citado na literatura do setor'),('8','CMV: o que é, como calcular e qual o percentual ideal, com referência da Abrasel','centraldovarejo.com.br'),('9','Páginas públicas de Toast, Square, Lightspeed, Oracle Simphony, Restaurant365, MarketMan, Saipos, Consumer e Colibri; Sischef, pelo catálogo B2B Stack','Consultadas em dezembro de 2026')],larg=[8,52,40])
h(2,'1.5','Informações adicionais')
h(3,'1.5.1','Origem do projeto')
p('O CashFood nasceu em 2017 como projeto de estágio supervisionado do curso de Sistemas de Informação da Unoeste. O levantamento de requisitos foi feito com o restaurante Mr. Taste (Pavanelli & Romeiro Ltda. EPP), de Presidente Venceslau, SP. Esta versão preserva os requisitos levantados e reconstrói o produto com tecnologia atual.')
h(3,'1.5.2','O que mudou desde 2017')
tab(['Aspecto','ERS de 2017','CashFood atual'],[
('Acesso','Programa instalado, um terminal por vez','Navegador, com vários terminais ao mesmo tempo, inclusive tablet e celular'),
('Tecnologia','Java 8, JavaFX e PostgreSQL 9.6','.NET 11, ASP.NET Core e PostgreSQL 19'),
('Entregas','Adiadas','Do pedido à porta, com os entregadores no mapa e localização só durante o turno'),
('Entrada de notas','Digitação; leitura de XML adiada','Digitação, leitura do XML da NF-e e busca na SEFAZ'),
('Extrato do banco','Conciliação adiada','Importação de OFX, com sugestões e confirmação'),
('Fichas e pré-preparos','Estruturas separadas','Uma só estrutura: uma ficha usa outra em qualquer profundidade e guarda versões'),
('Produção','Confundida com a receita do pré-preparo','Registro próprio, com rendimento real e custo de cada produção'),
('Indicadores','Só relatórios','Painel comparado com o habitual, para agir durante o turno'),
('Fechamento de caixa','Confirmação simples','Comparação entre dinheiro contado e esperado, com diferença registrada'),
('Estoque','Saldo e ajuste','Todo movimento registrado, com origem, custo e usuário'),
('Cliente e fornecedor','Cadastros separados','Uma pessoa pode ter vários papéis, sem cadastro duplicado')],leg='Principais diferenças entre as versões',larg=[20,34,46])
h(2,'1.6','Visão geral')
p('O capítulo 2 descreve o produto, seus usuários, funções e limites. O capítulo 3 especifica os requisitos: casos de uso, regras de negócio, requisitos não funcionais e interfaces. O capítulo 4 apresenta a solução técnica e o modelo conceitual. O capítulo 5 mostra as telas. Os apêndices trazem a rastreabilidade, a verificação e o dicionário de dados.')
# ===== 2
h(1,'2','Descrição geral do produto')
h(2,'2.1','Solução adotada')
p('Em 2017, duas alternativas foram avaliadas: um programa instalado no computador e um sistema web. A primeira foi escolhida pelo prazo. Esta versão adota a segunda, porque o atendimento em tablet e celular e o uso simultâneo por salão, caixa e cozinha dependem dela.','O sistema funciona em um computador do próprio estabelecimento, sem mensalidade de hospedagem. Os demais aparelhos acessam pela rede local. Também pode ser instalado em um servidor externo, desde que protegido por HTTPS.')
tab(['Componente','Versão','Licença','Custo'],[('.NET e ASP.NET Core','11','MIT','Sem custo'),('PostgreSQL','19','PostgreSQL License','Sem custo'),('Refit','18.2.1','MIT','Sem custo'),('Leaflet','1.9.4','BSD de 2 cláusulas','Sem custo'),('Imagens de mapa do OpenStreetMap','serviço','ODbL (dados)','Sem custo, com limite de uso e sem garantia. O endereço do serviço é configurável'),('MediatR','12.5.0','Apache 2.0','Sem custo nesta versão; a partir da 13, a licença é comercial'),('Docker Engine','atual','Apache 2.0','Sem custo. O Docker Desktop, para Windows e macOS, tem condições próprias para empresas maiores')],leg='Componentes principais e licenciamento',larg=[24,12,22,42])
h(3,'2.1.1','Requisitos de instalação')
tab(['Item','Necessário'],[('Servidor','Computador de 64 bits com Linux, Windows ou macOS e Docker com o plugin Compose'),('Memória','4 GB recomendados. Em repouso, os três componentes usaram cerca de 300 MB na medição feita para este documento'),('Disco','10 GB livres recomendados, dos quais cerca de 4 GB para as imagens de instalação'),('Terminais','Qualquer aparelho com navegador atual'),('Rede','Rede local entre o servidor e os terminais. Internet é necessária para instalar, atualizar, consultar a SEFAZ e usar o mapa das entregas'),('Entregas na rua','Endereço na internet com HTTPS, por domínio próprio ou túnel, e celular com navegador atual e localização')],larg=[20,80])
h(2,'2.2','Funções do produto')
p(f'O produto tem {sum(r[4]!="Adiado" for r in RF)} requisitos funcionais entregues: {sum(r[4]=="Atendido" for r in RF)} da ERS de 2017 e {sum(r[4]=="Novo" for r in RF)} novos. Outros {sum(r[4]=="Adiado" for r in RF)} continuam adiados. “Evidente” é a função que o usuário aciona; “Oculto”, a que o sistema executa sozinho.')
def tabrf(pref,leg): tab(['Referência','Função','Visibilidade','Categoria','Situação','Caso de uso'],[(f'<span class="nb">{r[0]}</span>',r[1],r[2],r[3],f'<span class="st {r[4]}">{r[4]}</span>',r[5]) for r in RF if r[0].startswith(pref)],leg=leg,larg=[12,34,12,13,11,18])
tabrf('RF_B','Requisitos básicos'); tabrf('RF_F','Requisitos fundamentais'); tabrf('RF_S','Requisitos de saída')
p('Todas as operações de gravação têm como atributo a tolerância a falhas, por transação de banco de dados. Os relatórios têm como atributo o tempo de resposta máximo de 10 segundos.')
h(2,'2.3','Características dos usuários')
p('Os usuários têm escolaridade e familiaridade com informática variadas. As telas usam as palavras do dia a dia do restaurante e dispensam treinamento formal; uma ambientação aos menus é suficiente. O guia de uso que acompanha o produto traz um passo a passo da primeira venda.')
S_='Sim'; N_='–'
tab(['Área','Entregador','Atendente','Gerente','Administrador'],[('Celular do entregador: próprio turno e próprios pedidos',S_,N_,N_,N_),('Salão: mesas, consumo e pagamentos',N_,S_,S_,S_),('Entregas: mapa, pedidos e saídas',N_,S_,S_,S_),('Abrir e fechar caixa',N_,S_,S_,S_),('Clientes',N_,S_,S_,S_),('Entregadores, acerto, área e taxas de entrega',N_,N_,S_,S_),('Suprir, sangrar e conferir caixa; histórico de turnos',N_,N_,S_,S_),('Cozinha, estoque, notas e fornecedores',N_,N_,S_,S_),('Financeiro e relatórios',N_,N_,S_,S_),('Mesas, grupos, formas de pagamento, contas e funcionários',N_,N_,S_,S_),('Usuários e dados do estabelecimento',N_,N_,N_,S_)],cls='cent',leg='Permissões por nível de acesso',larg=[44,14,14,14,14])
p('O cliente que recebe a entrega não tem usuário: acompanha o pedido por um link com endereço aleatório, que deixa de funcionar um dia depois da conclusão.')
h(2,'2.4','Limites, suposições e dependências')
ul(['O navegador do celular só envia a localização por HTTPS e com a tela do entregador aberta. Com a tela bloqueada ou outro aplicativo na frente, o envio para. Para isso existe a opção do aplicativo gratuito OwnTracks.','As distâncias são em linha reta. O sistema não calcula rotas: o botão “Abrir rota” usa o aplicativo de mapas do celular.','As imagens do mapa vêm do OpenStreetMap, serviço gratuito, sem garantia e com política de uso. Se ele ficar indisponível, o endereço de outro fornecedor pode ser configurado.','A localização é dado pessoal do entregador. O sistema só a registra no turno, guarda apenas a última posição e a apaga no encerramento, mas cabe à casa informar o entregador e definir a base legal, com orientação jurídica.','Não há integração com iFood e outros aplicativos de pedido.','O CashFood não emite documento fiscal. A conta impressa é uma conferência de consumo, e o estabelecimento deve cumprir suas obrigações fiscais por outro meio.','A leitura da NF-e confere estrutura, chave de acesso e presença do protocolo. Não valida a assinatura digital do fornecedor.','A SEFAZ não oferece busca pelo número da nota. A busca por número funciona sobre as notas já recebidas da fila; para as demais, é preciso a chave de acesso.','A fila da SEFAZ passa a ser formada a partir da primeira consulta e guarda os documentos por 90 dias. Sessenta dias sem consulta a interrompem.','A consulta à SEFAZ exige certificado A1 do mesmo CNPJ. Certificado A3 não é aceito. O limite de consultas é do CNPJ: outros programas que o usem dividem o mesmo limite.','Depois da ciência, a confirmação ou a recusa da operação deve ser feita fora do CashFood, conforme orientação do contador.','O CMV do painel é o teórico, calculado pelas fichas técnicas. Desperdício e porções fora do padrão só aparecem quando o estoque é contado e ajustado.','A conciliação depende de arquivo OFX baixado pelo usuário. Não há conexão com o banco, e um título só pode ser ligado a uma linha do extrato.','A leitura de NF-e foi testada com notas fictícias. Recomenda-se conferir com notas reais dos fornecedores antes do uso em produção.','Só há um caixa aberto por vez.','O backup é responsabilidade do estabelecimento e deve ser diário. O procedimento está no guia de instalação.','O acesso fora da rede local exige HTTPS, fornecido por um servidor intermediário que não faz parte do produto.','As taxas de cartão que vêm no sistema são exemplos. Cada estabelecimento deve informar as do seu contrato.'])
h(2,'2.5','Requisitos adiados')
p('Os itens abaixo foram solicitados no levantamento original e continuam fora do escopo. O RF_F30, o RF_F27 e os RF_F22 a RF_F24, também adiados em 2017, passaram a fazer parte do produto.')
tab(['Referência','Função','Motivo'],[('RF_F18, RF_F29','Gerar e cancelar cupom fiscal','Depende de certificado digital, credenciamento e homologação junto ao fisco'),('RF_F31','Recebimento por TEF','Depende de contrato e homologação com a operadora')],larg=[25,33,42])
# ===== 3
h(1,'3','Requisitos específicos')
h(2,'3.1','Diagramas de casos de uso')
p('O gerente pode executar tudo o que o atendente executa, e o administrador, tudo o que o gerente executa. Para manter os diagramas legíveis, cada caso aparece ligado ao nível mais baixo que tem acesso a ele. Em amarelo, com borda tracejada, estão as funções que o sistema executa sozinho.')
i1=['UC07','UC08','UC09','UC10','UC11','UC12','UC13','UC14','UC15','UC16']
fig(ucd(['Atendente'],[],ov(i1,{'UC13':'Identificar cliente'}),{'Atendente':range(10)},{},[('RF_F25','Atualizar estoque'),('RF_F32','Gerar a receber')],[(1,0),(2,0),(3,0),(4,0),(8,1),(9,1)],'Salão'),'Casos de uso do salão')
i2=['UC01','UC02','UC05','UC03','UC04','UC06']
fig(ucd(['Atendente'],['Gerente'],ov(i2),{'Atendente':[0,1,2]},{'Gerente':[3,4,5]},titulo='Acesso e caixa'),'Casos de uso de acesso e caixa')
i3=['UC17','UC18','UC19','UC20','UC21','UC22','UC32']
fig(ucd(['Gerente'],[],ov(i3,{'UC18':'Registrar produção','UC20':'Receber nota digitada','UC21':'Receber XML da NF-e'}),{'Gerente':range(7)},{},[('RF_F38','Recalcular custos'),('RF_F25','Atualizar estoque'),('RF_F28','Gerar a pagar')],[(0,0),(1,0),(1,1),(3,0),(3,1),(3,2),(4,0),(4,1),(4,2),(5,1)],'Cozinha, estoque e compras'),'Casos de uso de cozinha, estoque e compras')
i5=['UC36','UC37','UC39','UC38','UC40','UC42','UC41','UC43']
fig(ucd(['Atendente','Entregador'],['Gerente','Cliente'],ov(i5,{'UC36':'Registrar pedido','UC37':'Registrar saída','UC39':'Acompanhar no mapa','UC40':'Trabalhar em turno','UC42':'Acompanhar pedido'}),{'Atendente':[0,1,2,3],'Entregador':[3,4]},{'Gerente':[6,7],'Cliente':[5]},titulo='Entregas'),'Casos de uso de entregas')
i4=['UC23','UC24','UC25','UC26','UC27','UC33','UC29','UC31','UC28','UC30','UC34']; i4.insert(7,'UC35'); i4.insert(8,'UC44')
fig(ucd(['Gerente'],['Atendente','Administrador'],ov(i4,{'UC34':'Configurar certificado','UC44':'Atender pedido (LGPD)'}),{'Gerente':range(11)},{'Atendente':[10],'Administrador':[10,11,12]},titulo='Financeiro, cadastros e relatórios'),'Casos de uso de financeiro, cadastros e relatórios')
h(2,'3.2','Especificação dos casos de uso')
p('Requisito especial comum a todos os casos que gravam dados: tolerância a falhas, por transação de banco de dados (RNF02). Nos fluxos alternativos, o número indica o passo do fluxo básico em que a situação ocorre.')
for u in UC:
    n=int(u['id'][2:]); h(3,f'3.2.{n}',f'{u["id"]} {u["nome"]}')
    w(f'<table class="uc"><tbody><tr><th>Referências</th><td>{u["refs"]}</td></tr><tr><th>Descrição</th><td>{u["desc"]}</td></tr><tr><th>Atores</th><td>{u["atores"]}</td></tr><tr><th>Pré-condições</th><td>{u["pre"]}</td></tr><tr><th>Pós-condições</th><td>{u["pos"]}</td></tr><tr><th>Fluxo básico</th><td><ol>'+''.join(f'<li>{e(x)}</li>' for x in u['fluxo'])+'</ol></td></tr><tr><th>Fluxos alternativos</th><td class="fa">'+''.join(f'<p><b>{a}</b>{e(b)}</p>' for a,b in u['alt'])+'</td></tr></tbody></table>')
h(2,'3.3','Regras de negócio')
tab(['Código','Regra','Descrição'],[(f'<b>{a}</b>',b,c) for a,b,c in RN],larg=[9,21,70])
h(3,'3.3.1','Exemplo de composição e baixa de estoque')
p('O prato abaixo, da base de demonstração, mostra como a composição funciona. Ao vender um estrogonofe, o sistema baixa 100 g da base, 200 g de arroz cozido e 40 g de batata palha. A carne e o creme de leite não são tocados nesse momento: saíram do estoque quando a base foi produzida.')
fig(dot(f'digraph{{rankdir=LR;bgcolor="transparent";ranksep=.8;nodesep=.2;node[shape=box,style="filled,rounded",{F},fontsize=11,color="#0b6b5e",fillcolor="#dcefeb"];edge[{F},fontsize=10,color="#52646b"];P[label="Estrogonofe de carne\\nficha técnica, vendido",fillcolor="#0b6b5e",fontcolor=white];B[label="Estrogonofe (base)\\npré-preparo, com saldo"];A[label="Arroz branco cozido\\npré-preparo, com saldo"];T[label="Batata palha\\ninsumo, com saldo"];I[label="carne, cebola, creme\\nde leite e outros insumos",fillcolor="#f1f4f5",color="#84939a"];J[label="arroz agulhinha\\ne outros insumos",fillcolor="#f1f4f5",color="#84939a"];P->B[label="100 g"];P->A[label="200 g"];P->T[label="40 g"];B->I[label="na produção",style=dashed];A->J[label="na produção",style=dashed];}}'),'Composição de um prato: linhas cheias baixam na venda; tracejadas, na produção')
h(2,'3.4','Estados')
tab(['Entidade','Estados e transições'],[
('Mesa no mapa','<b>Livre</b> → <b>Ocupada</b> ao abrir → <b>Conta pedida</b> ao pedir a conta (pode ser desfeito) → <b>Livre</b> ao quitar ou liberar sem consumo'),
('Venda','<b>Aberta</b> → <b>Fechada</b> com saldo zero, ou <b>Cancelada</b> se não houve consumo'),
('Caixa','<b>Aberto</b> → <b>Fechado</b> → <b>Conferido</b>'),
('Entrega','<b>Em preparo</b> → <b>Pronta</b> → <b>Em rota</b> → <b>Entregue</b>. Quando ninguém recebe, <b>Não entregue</b> → <b>Pronta</b> ou <b>Cancelada</b>. Pode ser cancelada antes de sair, e uma saída lançada por engano volta a <b>Pronta</b>'),
('Título','<b>Em aberto</b> → <b>Quitado</b>, ou <b>Cancelado</b>. Um título quitado pela conciliação volta a <b>Em aberto</b> se ela for desfeita; nos demais casos, quitado e cancelado são finais'),
('Importação de NF-e','<b>Pendente</b> → <b>Processada</b>, ou descartada antes disso'),
('Nota na SEFAZ','<b>Só o resumo</b> → <b>Ciência registrada</b> → <b>XML disponível</b> → <b>Em conferência</b> → <b>Lançada</b>. Pode passar a <b>Cancelada</b> pelo fornecedor antes de ser lançada'),
('Linha do extrato','<b>Pendente</b> → <b>Conciliada</b> ou <b>Ignorada</b>. As duas voltam a pendente ao desfazer')],leg='Ciclo de vida das principais entidades',larg=[22,78])
h(2,'3.5','Requisitos de saída')
tab(['Referência','Conteúdo','Filtros'],[
('RF_S1 Ranking de produtos','Quantidade, faturamento, margem e CMV por produto','Período; ordem por quantidade, faturamento ou margem'),
('RF_S2 Fluxo de caixa','Entradas, saídas, valores previstos e saldo por dia; saldo inicial e final','Período, inclusive futuro, e conta corrente'),
('RF_S3 Mapa de clientes','Clientes, vendas e faturamento por cidade e bairro. É uma tabela com barras, não um mapa geográfico','Período'),
('RF_S4 Faturamento','Mesas, pessoas, faturamento, ticket por mesa e CMV por dia','Período'),
('RF_S5 e RF_S6 Contas','Títulos com totais em aberto, vencidos e quitados','Pessoa ou descrição, situação, conta e vencimento'),
('RF_S7 Ficha técnica','Ingredientes, rendimento, custo, margem, CMV e preço sugerido','Nome ou código e tipo'),
('RF_S8 Pré-preparo','Receita e histórico de produções, com custo real','Nome ou código'),
('RF_S9 Painel de indicadores','Indicadores de vendas, salão, caixa, clientes, cozinha, estoque, financeiro e entregas, comparados com o habitual (seção 3.5.1)','Hoje, 7 dias ou 4 semanas'),
('RF_S10 Movimentos de estoque','Entradas e saídas com origem, saldo após, custo, motivo e usuário','Produto, origem e período'),
('RF_S11 Indicadores de entrega','Prazo, tempos por etapa, custo e produtividade, por entregador, distância e bairro; motivos de não entrega (seção 3.5.3)','Período')],larg=[25,45,30])
h(3,'3.5.1','Indicadores do painel')
p('O RF_S9 reúne os indicadores abaixo. Todos são calculados a partir do que o sistema já registra; nenhum exige digitação extra.')
tab(['Área','Indicador','Cálculo','Decisão que apoia'],[
('Vendas','Faturamento, por hora e por dia','Total das mesas fechadas','Agir ainda durante o turno'),
('Vendas','Gasto por pessoa e por mesa','Faturamento ÷ pessoas; faturamento ÷ mesas fechadas','Oferta de bebidas, entradas e sobremesas'),
('Salão','Giro e permanência','Mesas fechadas ÷ mesas ativas, por dia de funcionamento; tempo médio entre abrir e fechar','Ritmo do atendimento e número de mesas'),
('Salão','Ocupação agora','Mesas e lugares ocupados, valor em aberto','Distribuição da equipe'),
('Salão','Quando a casa enche','Média de pessoas que chegam por hora e dia da semana, em 4 semanas','Escala da equipe'),
('Salão','Cancelamentos','RN27','Erros de lançamento e de cozinha'),
('Caixa','Dinheiro esperado e diferenças','RN10; soma das diferenças dos turnos fechados','Conferência e controle'),
('Caixa','Formas de pagamento e taxas','Participação de cada forma; taxas ÷ recebido','Negociação de taxas'),
('Clientes','Identificados e retorno','Vendas com cliente ÷ vendas fechadas; clientes do período com duas visitas ou mais no histórico','Relacionamento'),
('Cozinha','CMV e margem bruta','RN26, comparado à meta do estabelecimento','Preço e custo'),
('Cozinha','Classificação do cardápio','RN25','Manter, reajustar, promover ou retirar'),
('Cozinha','Produção e rendimento','Rendimento real ÷ previsto; custo do que foi produzido','Padrão das receitas'),
('Estoque','Valor parado e cobertura','Saldo × custo médio; valor ÷ consumo médio por dia em 4 semanas','Volume de compra'),
('Estoque','Repor primeiro','Produtos com menos dias de saldo no ritmo atual','Lista de compras'),
('Estoque','Perdas em ajustes','RN26','Desperdício e desvios'),
('Entregas','Em andamento, no prazo e tempo até a porta','RN36; entregas de hoje ou do período','Reforçar cozinha ou entregadores'),
('Financeiro','Saldo previsto em 7 dias','RN28','Pagamentos e compras da semana')],leg='Indicadores do painel',larg=[11,22,41,26])
h(3,'3.5.2','Como os indicadores foram escolhidos')
p('Foram consultadas, em dezembro de 2026, as páginas públicas de dez sistemas de gestão para restaurantes. A tabela registra o que cada um divulga, e não uma avaliação dos produtos.')
tab(['Sistema','O que divulga','Aproveitado no CashFood'],[
('Toast','Vendas, pessoas, gasto por pessoa, cancelamentos e vendas por hora','Faixa principal e faturamento por hora'),
('Square','Comparação com o mesmo dia da semana anterior','Comparação por dia da semana (RN24)'),
('Lightspeed','Ocupação em mapa de calor e quadrante do cardápio','Quando a casa enche e classificação do cardápio'),
('Oracle Simphony','Giro de mesas, tempo médio e gasto por pessoa','Giro e permanência'),
('Restaurant365','Variação entre consumo real e teórico','Separação entre CMV e perdas (RN26)'),
('MarketMan','Custo real e teórico dos alimentos','Separação entre CMV e perdas (RN26)'),
('Saipos','Faturamento, ticket médio, cancelamentos, vendas por hora e pratos mais vendidos','Cancelamentos em valor e quantidade; mais vendidos'),
('Consumer','Ticket médio, itens mais vendidos e curva ABC','Mais vendidos, com faturamento e CMV'),
('Sischef','CMV e lucratividade (segundo catálogo de terceiros)','CMV e margem bruta'),
('Colibri','Relatórios de vendas, financeiro e operação em tempo real','Atualização automática')],leg='Sistemas consultados',larg=[18,44,38])
p('A classificação do cardápio segue a engenharia de cardápio de Kasavana e Smith, com o corte usual de 70%. A meta de CMV é do estabelecimento; como referência, a Abrasel cita de 25% a 40% do faturamento.')
p('Alguns indicadores comuns nesses sistemas ficaram de fora porque faltam dados para calculá-los corretamente:')
ul(['<b>Custo de mão de obra e custo primário (CMV mais mão de obra):</b> o sistema não registra horas trabalhadas nem encargos.','<b>Receita por lugar disponível por hora:</b> o horário de funcionamento não é cadastrado.','<b>CMV real:</b> depende de contagens periódicas completas do estoque.'])
h(3,'3.5.3','Indicadores de entrega')
p('O RF_S11 reúne os indicadores que aparecem com mais frequência nas fontes consultadas e que podem ser calculados sem digitação extra. As referências vêm de fornecedores estrangeiros e servem como ponto de partida, não como meta da casa.')
tab(['Indicador','Cálculo','Referência','Decisão que apoia'],[
('No prazo prometido','Entregues até o horário prometido ÷ entregues (RN36)','95% ou mais; abaixo de 90%, investigar (Shipday)','Rever prazos das faixas ou reforçar a equipe'),
('Do pedido à porta','Média do registro à entrega, dividida em preparo, espera e rota','–','Saber se a demora é da cozinha, da saída ou do trajeto'),
('De primeira','Entregues na primeira saída ÷ entregues','–','Conferir endereço e telefone no pedido'),
('Custo por entrega','(repasses + adicionais dos acertos) ÷ entregues, ao lado das taxas cobradas','–','Ajustar taxa e repasse'),
('Entregas por hora','Entregues ÷ horas em turno','2 a 4 por hora (Shipday)','Montar a escala de entregadores'),
('Nota dos clientes','Média das notas de 1 a 5','–','Qualidade do atendimento na porta'),
('Confirmadas com código','Entregas com código ÷ entregues','–','Evitar entregas contestadas'),
('Participação','Faturamento das entregas ÷ faturamento da casa','–','Peso do canal nas vendas'),
('Não entregues e canceladas','Quantidade e motivos','–','Corrigir a causa mais frequente')],leg='Indicadores de entrega',larg=[18,32,24,26])
h(3,'3.5.4','Como o controle de entregas foi definido')
p('Foram consultadas, em dezembro de 2026, as páginas públicas de sistemas brasileiros e estrangeiros de entrega. A tabela registra o que cada um divulga, e não uma avaliação dos produtos.')
tab(['Sistema','O que divulga','Aproveitado no CashFood'],[
('iFood','Código de 4 dígitos na entrega; agrupamento de pedidos','Código de confirmação; vários pedidos por saída'),
('Foody Delivery','Motoboys em mapa ao vivo, link para o cliente, aplicativo, turnos e acerto','Mapa como tela central, link, turno e acerto'),
('Saipos Entregador','Posição por GPS, fila e acerto','Lista de entregadores com situação e distância'),
('Consumer','Aplicativo do entregador e taxas por faixa','Tela do entregador e faixas de distância'),
('Goomer e Meu Cardápio AI','Taxa por distância','Taxa e prazo por distância'),
('Onfleet','Localização só em serviço; comprovação da entrega','Localização só no turno (RN30)'),
('Shipday','Mapa ao vivo; posição considerada antiga depois de 2 minutos; indicadores','Aviso de falta de sinal; referências dos indicadores'),
('Bringg','Localização do entregador para o cliente','Cliente vê o entregador só com o pedido em rota'),
('Tookan','Acompanhamento de entregadores e tarefas','Situação do entregador: na loja, em entrega ou voltando'),
('Toast e Square','Acompanhamento por parceiro ou avisos ao cliente','Envio do link por WhatsApp')],leg='Sistemas de entrega consultados',larg=[20,42,38])
p('O navegador do celular foi escolhido no lugar de um aplicativo próprio: funciona em qualquer aparelho, sem loja de aplicativos. O limite é a tela bloqueada, coberto pelo OwnTracks, que é livre e envia a posição para a própria casa, sem passar por terceiros.')
h(2,'3.6','Requisitos não funcionais')
tab(['Código','Atributo','Requisito','Como foi verificado'],[(f'<b>{a}</b>',b,c,d) for a,b,c,d in RNF],larg=[10,16,42,32])
h(2,'3.7','Requisitos de interface externa')
h(3,'3.7.1','Interfaces do usuário')
p('A interface é uma aplicação web em português. O menu lateral traz as áreas de trabalho, e as páginas de cada área aparecem como abas. O mapa do salão mostra o estado de cada mesa por cor e texto, e o das entregas, a loja, os entregadores e os destinos. O entregador e o cliente têm telas próprias, sem menu. Em tablets, o menu vira uma faixa estreita; em celulares, abre por um botão. O capítulo 5 apresenta as telas.')
h(3,'3.7.2','Interfaces de software')
ul(['<b>NF-e:</b> leitura de arquivos XML do modelo 55 enviados pelo usuário ou recebidos da SEFAZ.','<b>SEFAZ, Ambiente Nacional:</b> serviço NFeDistribuicaoDFe, para consultar a fila e a chave de acesso, e NFeRecepcaoEvento4, para registrar a Ciência da Operação (evento 210210). Comunicação por SOAP 1.2 sobre HTTPS, com autenticação pelo certificado A1. Os ambientes de produção e homologação são escolhidos na instalação.','<b>Mapa:</b> imagens do OpenStreetMap, pedidas pelo navegador e exibidas com Leaflet. O fornecedor é configurável.','<b>CEP:</b> consulta ao serviço público AwesomeAPI para obter a rua e um ponto aproximado. Só o CEP é enviado. Sem resposta, o preenchimento é manual.','<b>OwnTracks:</b> recebimento da posição em modo HTTP, com chave própria de cada entregador.','<b>OFX:</b> leitura de extratos de conta corrente nas versões 1.x (SGML) e 2.x (XML).','<b>API REST:</b> todas as funções ficam disponíveis em <span class="nb">/api/v1</span>, com autenticação por token e documentação em Swagger. Por padrão, ela só é acessível no próprio servidor.','<b>Banco de dados:</b> PostgreSQL 19, instalado com o sistema.'])
h(3,'3.7.3','Interfaces de hardware')
p('Não há integração direta com equipamentos. A conta da mesa é impressa pelo navegador em qualquer impressora configurada no aparelho. O GPS do celular do entregador é lido pelo navegador ou pelo OwnTracks.')
h(3,'3.7.4','Interfaces de comunicação')
p('Os terminais acessam o sistema por HTTP na rede local, na porta 5190. Salão, caixa, cozinha e estoque não dependem de internet. Usam conexão externa, na porta 443, a consulta à SEFAZ, a consulta de CEP e as imagens do mapa.','O celular do entregador e o link do cliente chegam pela internet, por HTTPS, a uma porta separada (5195 no servidor), que só atende essas telas. A instalação inclui um componente opcional que obtém o certificado HTTPS.')
# ===== 4
h(1,'4','Solução técnica')
h(2,'4.1','Arquitetura')
p('O sistema roda em três contêineres. As telas nunca acessam o banco: falam apenas com a API, que concentra regras e permissões.')
fig(dot(f'digraph{{rankdir=LR;bgcolor="transparent";nodesep=.35;ranksep=.7;compound=true;node[shape=box,style="filled,rounded",{F},fontsize=11,color="#0b6b5e",fillcolor="#dcefeb",margin="0.18,0.1"];edge[{F},fontsize=10,color="#52646b"];N[label="Navegador\\ncomputador, tablet,\\ncelular",fillcolor=white,color="#17252a"];subgraph cluster_s{{label="Servidor do estabelecimento (Docker)";{F};fontsize=11;style="rounded";color="#84939a";W[label="web\\nRazor Pages"];A[label="api\\nregras, permissões\\ne segundo plano"];D[label="db\\nPostgreSQL 19",shape=cylinder,style=filled];}}C[label="Entregador e cliente\\ncelular",fillcolor=white,color="#17252a"];C->W[label="HTTPS, porta própria"];X[label="CEP\\nAwesomeAPI",fillcolor=white,color="#17252a"];A->X[label="HTTPS"];F[label="SEFAZ\\nAmbiente Nacional",fillcolor=white,color="#17252a"];A->F[label="SOAP, HTTPS"];N->W[label="HTTP 5190"];W->A[label="REST"];A->D[label="SQL"];}}'),'Componentes em execução')
tab(['Camada','Responsabilidade'],[('Domain','Entidades, cálculos e regras puras, sem dependência externa'),('Application','Casos de uso como comandos e consultas, validações e contratos'),('Infrastructure','Acesso ao banco com Dapper, migrações, leitores de NF-e e OFX, cliente da SEFAZ e mensagens internas'),('API','Rotas REST, autenticação, autorização e documentação'),('Web','Telas em Razor Pages, que consomem a API')],leg='Camadas do código',larg=[22,78])
p('Quando o custo de um produto muda, o aviso é gravado na mesma transação da mudança e processado em segundo plano. Se o sistema for interrompido, o recálculo acontece quando ele voltar.')
h(2,'4.2','Modelo conceitual')
p('O modelo foi dividido em seis partes. Cada caixa mostra a chave e os principais atributos. Caixas cinza pertencem a outra parte. A barra indica “um”, e o pé de galinha, “muitos”. O dicionário completo está no apêndice C.')
fig(er(['pessoa','telefone','cliente','fornecedor','funcionario','usuario','categoria','grupo','cidade','estado'],['produto']),'Modelo conceitual: pessoas, acesso e cadastros')
fig(er(['produto','produto_tributacao','ficha_tecnica','ficha_tecnica_item','producao','combo_item','movimento_estoque'],['grupo','venda_item','nota_fiscal','usuario']),'Modelo conceitual: cozinha e estoque')
fig(er(['caixa','caixa_movimento','venda','venda_item','venda_item_escolha','mesa'],['cliente','produto','titulo','usuario','conta_corrente']),'Modelo conceitual: vendas e caixa')
fig(er(['nota_fiscal','nota_fiscal_item','fornecedor_produto','nfe_importacao','titulo','meio_pagamento','conta_corrente'],['fornecedor','produto','venda','caixa','banco']),'Modelo conceitual: compras e financeiro')
fig(er(['entrega','entregador','entregador_turno','entregador_posicao','acerto_entrega','faixa_entrega'],['venda','pessoa','usuario','caixa','titulo','meio_pagamento']),'Modelo conceitual: entregas')
p('A entrega é uma venda sem mesa: itens, pagamentos e títulos são os mesmos do salão. A <b>faixa_entrega</b> não se liga às demais, porque a taxa e o prazo são copiados para o pedido.')
fig(er(['extrato_importacao','extrato_lancamento','extrato_titulo','nfe_destinada','certificado_digital'],['titulo','conta_corrente','usuario']),'Modelo conceitual: extrato bancário e SEFAZ')
p('A tabela <b>nfe_destinada</b> se relaciona com <b>nfe_importacao</b> e <b>nota_fiscal</b> pela chave de acesso, sem chave estrangeira, porque a nota pode chegar primeiro por qualquer um dos caminhos.')
# ===== 5
h(1,'5','Telas do sistema')
p('As imagens são da versão entregue, com a base de demonstração. Nomes, documentos, endereços e valores são fictícios. O mapa das imagens é ilustrativo; no uso real, aparecem as ruas da cidade. As telas que não mudaram desde a versão 2.2 foram mantidas, e por isso o menu delas ainda não mostra Entregas.')
def par(a,b): 
    w('<div class="par">'); fig(img(a[0]),a[1]); fig(img(b[0]),b[1]); w('</div>')
h(2,'5.1','Acesso e painel')
fig(img('hoje'),'Hoje: indicadores do dia comparados com o habitual e o que precisa de atenção (RF_S9)','med')
fig(img('painel-dias'),'Hoje, continuação: movimento por dia e por hora, mais vendidos e classificação do cardápio (RF_S9)')
fig(img('painel-areas'),'Hoje, continuação: quadros de cada área (RF_S9)')
fig(img('painel-7dias'),'O mesmo painel em 7 dias, comparado com os 7 anteriores (RF_S9)','med')
fig(img('entrar'),'Entrada no sistema (RF_F33)','med')
h(2,'5.2','Salão')
fig(img('salao'),'Mapa do salão: livre, ocupada e conta pedida (RF_F12)','med')
fig(img('mesa'),'Comanda, cardápio e itens prontos para lançar (RF_F15, RF_F16, RF_F17)','med')
par(('mesa-abrir','Abertura de mesa (RF_F12)'),('combo-escolha','Escolhas de um combo (RF_F7, RF_F15)'))
par(('transferir-item','Transferência de item (RF_F14)'),('transferir-mesa','Mudança de mesa (RF_F13)'))
par(('cliente-mesa','Identificação do cliente (RF_F35)'),('conta','Conta para conferência e impressão (RF_F36)'))
fig(img('pagar'),'Recebimento de alguns itens em dinheiro (RF_F19, RF_F20)','med')
h(2,'5.3','Entregas')
fig(img('entregas'),'Entregas agora: loja, entregadores em turno e destinos (RF_F40, RF_F23)','med')
fig(img('entrega-nova'),'Novo pedido: cliente reconhecido pelo telefone, ponto no mapa, taxa e prazo (RF_F22)','med')
par(('entrega-pedido','Pedido em rota, com código e link do cliente (RF_F24)'),('entrega-acerto','Acerto com o entregador (RF_F42)'))
par(('entregadores','Entregadores e turnos (RF_B12, RF_F41)'),('entrega-area','Faixas de distância e ponto da loja (RF_B13)'))
fig('<div class="tres">'+img('movel-entregador')+img('movel-rastreio')+img('movel-entregue')+'</div>','Celular do entregador (RF_F41), acompanhamento pelo cliente e avaliação (RF_F43)')
h(2,'5.4','Caixa')
fig(img('caixa'),'Turno aberto, com dinheiro esperado e recebimentos (RF_F21)','med')
par(('caixa-fechado','Abertura do caixa e histórico (RF_F9)'),('sangria','Sangria (RF_F11)'))
par(('caixa-fechar','Fechamento com o dinheiro contado (RF_F21)'),('caixa-turno','Turno fechado, à espera de conferência (RF_F34)'))
h(2,'5.5','Cozinha')
fig(img('ficha'),'Ficha técnica com custo, CMV e preço sugerido (RF_F6)','med')
par(('fichas','Lista de pratos e pré-preparos (RF_S7)'),('producao','Produção de pré-preparo (RF_F5, RF_S8)'))
par(('combos','Lista de combos (RF_F7)'),('combo-editar','Etapas e opções do combo (RF_F7)'))
h(2,'5.6','Estoque e compras')
fig(img('nfe-conferir'),'Conferência dos itens de uma NF-e (RF_F30)')
fig(img('sefaz'),'Notas emitidas para o CNPJ, recebidas da SEFAZ (RF_F39)','med')
par(('sefaz-chave','Busca de uma nota pela chave de acesso (RF_F39)'),('certificado','Certificado digital (RF_B11)'))
par(('notas','Importação e notas pendentes (RF_F30)'),('nota-ver','Nota lançada e contas geradas (RF_F28)'))
par(('nota-digitar','Digitação de nota (RF_F8)'),('ajuste','Ajuste de estoque (RF_F26)'))
par(('estoque','Saldos, com itens abaixo do mínimo em vermelho (RF_F26)'),('movimentos','Movimentos de estoque (RF_S10)'))
par(('produtos','Lista de produtos (RF_B6)'),('produto-editar','Cadastro de produto (RF_B6)'))
h(2,'5.7','Financeiro')
fig(img('pagar-lista'),'Contas a pagar, com vencidas em destaque (RF_F4, RF_S5)','med')
par(('titulo-lancar','Lançamento de despesa em parcelas (RF_F1)'),('quitar','Registro de pagamento (RF_F4)'))
par(('receber-lista','Contas a receber (RF_F3, RF_S6)'),('contas','Contas correntes e saldos (RF_B4)'))
fig(img('conciliacao'),'Conciliação: linhas do extrato e sugestões do sistema (RF_F27)','med')
par(('conciliacao-linha','Boleto pago com juros, ligado à conta em aberto (RF_F27)'),('conciliacao-ok','Linhas conciliadas, com a opção de desfazer (RF_F27)'))
h(2,'5.8','Relatórios')
fig(img('rel-entregas'),'Indicadores de entrega (RF_S11)','med')
fig(img('fluxo'),'Fluxo de caixa realizado e previsto (RF_S2)','med')
fig(img('faturamento'),'Faturamento por período (RF_S4)','med')
par(('ranking','Ranking de produtos (RF_S1)'),('mapa-clientes','Clientes por bairro (RF_S3)'))
h(2,'5.9','Cadastros e ajustes')
par(('privacidade','Pedidos e prazos (RF_F45)'),('movel-privacidade','Aviso público (RF_F44)'))
par(('clientes','Clientes (RF_B2)'),('cliente-editar','Cadastro de cliente (RF_B2)'))
par(('fornecedores','Fornecedores (RF_B1)'),('funcionarios','Funcionários (RF_B3)'))
par(('meios','Formas de pagamento (RF_B5)'),('grupos','Grupos e categorias (RF_B7)'))
par(('mesas','Mesas (RF_B8)'),('usuarios','Usuários e níveis de acesso (RF_B10)'))
fig(img('estabelecimento'),'Dados do estabelecimento (RF_B9)','med')
h(2,'5.10','Uso no celular')
fig('<div class="tres">'+img('movel-hoje')+img('movel-salao')+img('movel-mesa')+'</div>','Painel, mapa do salão e comanda em tela de celular')
# ===== apêndices
h(1,'A','Apêndice: matriz de rastreabilidade')
p('Liga cada requisito entregue ao caso de uso, à tela, à rota da API e à forma de verificação. As rotas começam em <span class="nb">/api/v1</span>. Na coluna “Verif.”, A é teste automático e N, execução no navegador com a versão entregue.')
tab(['Requisito','Caso de uso','Tela','Rota da API','Verif.'],[(f'<b class="nb">{r[0]}</b> {r[1]}',r[5],r[6],r[7].replace('/','/<wbr>'),f'<span class="nb">{r[8]}</span>') for r in RF if r[4]!='Adiado'],larg=[30,14,24,24,8])
h(1,'B','Apêndice: verificação')
p('A versão descrita foi verificada por 123 testes automáticos, todos aprovados em 25/12/2026, e pela execução dos fluxos no navegador. Os testes de integração usam um banco PostgreSQL real, criado e descartado a cada execução.')
tab(['Tema','O que os testes automáticos comprovam'],[
('Composição e custo','Prato consome o pré-preparo, e não os insumos dele; fichas aninhadas multiplicam quantidades; conversão de unidade e fator de correção; ciclos recusados'),
('Estoque','Cancelamento devolve o que foi baixado; saldo inicial gera movimento; a última unidade disputada é vendida uma só vez'),
('Vendas','Pagamento por item, avulso e total fecham a mesa; combo exige uma escolha por etapa; reenvio não duplica o lançamento'),
('Produção e custos','Produção baixa insumos e apura o custo pelo rendimento real; compra mais cara recalcula os pratos'),
('NF-e','Leitura com impostos e duplicatas; arquivo inválido recusado; cria fornecedor e contas, e aprende o vínculo; confirmações simultâneas geram uma única entrada'),
('SEFAZ (simulada)','Fila lida em lotes e nota achada pelo número; XML só depois da ciência, com a assinatura conferida; limite por hora, bloqueio por consumo indevido e queda do serviço; nota cancelada recusada'),
('Certificado','CNPJ lido do certificado; senha errada e CNPJ de outra empresa recusados; conteúdo cifrado e legível só com o segredo da instalação'),
('Conciliação','Formatos de valor, codificação e desvios conhecidos dos bancos; reimportação sem repetir; depósitos de cartão somados; quitação na data do banco; saldos iguais ao final; desfazer; disputa pela mesma linha'),
('Financeiro','Parcelas somam o valor exato; venda em dinheiro nasce quitada e no crédito fica em aberto; título quitado não muda'),
('Acesso','Sem autenticação, nada é acessível; atendente restrito à sua área; usuário inativado perde o acesso na hora'),
('Painel','Venda, cancelamento, mesa aberta e perda mudam os indicadores certos; totais por hora, por dia e por forma de pagamento iguais ao faturamento; comparação só com histórico completo; classificação do cardápio por categoria; período inválido recusado'),
('Entregas','Do pedido ao acerto, estoque, caixa e painel conferem; taxa pela distância e recusa fora da área; código errado recusado; não entregue volta à fila; mapa só com posições do turno; cliente vê o entregador só em rota; entregador não alcança pedidos de outros'),
('Privacidade','Cliente sem RG, sexo nem nascimento; exportação completa; eliminação alcança cadastro, telefones e entregas e invalida o link; prazo vencido anonimiza sozinho; quem tem contrato não é eliminado; atendente sem acesso; link do cliente fora dos registros'),
('Integrações HTTP','O contrato Refit das telas corresponde às rotas da API; coordenadas e valores viajam sem depender do idioma do servidor; toda rota declara quem pode usá-la'),
('Relatórios','Respondem e conferem entre si')],larg=[22,78])
h(2,'B.1','O que ainda não foi verificado')
ul(['Conformidade jurídica com a LGPD. O sistema oferece os recursos; bases legais, contratos e rotinas da casa precisam da revisão de um advogado.','Entregas com celular e trajeto reais. O fluxo completo foi executado no navegador com GPS simulado.','OwnTracks em um celular. A mensagem foi simulada no formato documentado pelo aplicativo.','Publicação na internet com domínio e certificado HTTPS reais.','Consulta à SEFAZ com certificado real. Os endereços oficiais responderam à conexão, mas toda a troca de mensagens foi testada com uma SEFAZ simulada, construída a partir da Nota Técnica 2014.002. Recomenda-se o primeiro uso em homologação ou com acompanhamento.','Leitura de NF-e de fornecedores reais.','Extratos OFX de bancos reais. Os testes usam arquivos fictícios que reproduzem desvios relatados em projetos públicos.','Instalação em Windows e macOS.','Impressão da conta em papel, inclusive em impressora térmica.','Envio do logotipo do estabelecimento pela tela de Ajustes.','Uso prolongado, painel com dados de uma casa real e, nas demais telas, volume maior que o da demonstração.'])
h(1,'C','Apêndice: dicionário de dados')
p('Gerado a partir do banco da versão entregue. PK é chave primária, e FK, chave estrangeira. “Obrig.” indica campo de preenchimento obrigatório.')
G=[('Cadastros',{'pessoa':'Dados comuns de clientes, fornecedores e funcionários','telefone':'Telefones de uma pessoa','cliente':'Papel de cliente','fornecedor':'Papel de fornecedor','funcionario':'Papel de funcionário, com dados do contrato','usuario':'Acesso ao sistema','estado':'Unidades da federação','cidade':'Municípios','banco':'Instituições bancárias','categoria':'Agrupa grupos de produtos','grupo':'Agrupa produtos no cardápio e no estoque','produto':'O que a casa compra, produz ou vende','produto_tributacao':'Dados fiscais do produto','mesa':'Mesas do salão','parametros_sistema':'Dados do estabelecimento e meta de CMV; tem uma única linha'}),
('Cozinha e estoque',{'ficha_tecnica':'Versões da receita de um produto','ficha_tecnica_item':'Ingredientes de uma versão','producao':'Execuções de um pré-preparo','combo_item':'Opções de cada etapa do combo','movimento_estoque':'Entradas e saídas de estoque'}),
('Vendas e caixa',{'caixa':'Turnos de caixa','caixa_movimento':'Sangrias e suprimentos','venda':'Atendimento de uma mesa ou pedido de entrega','venda_item':'Itens da comanda','venda_item_escolha':'Opções escolhidas em um combo'}),
('Entregas',{'entrega':'Dados de entrega de uma venda','entregador':'Papel de entregador, com veículo e valor por entrega','entregador_turno':'Turnos de trabalho dos entregadores','entregador_posicao':'Localizações recebidas durante o turno, só a última de cada turno aberto','acerto_entrega':'Acertos feitos com entregadores','faixa_entrega':'Taxa e prazo por distância'}),
('Privacidade',{'privacidade_registro':'Exportações e eliminações de dados pessoais, sem repetir o dado'}),
('Compras e financeiro',{'nota_fiscal':'Notas de entrada','nota_fiscal_item':'Itens da nota','fornecedor_produto':'Ligação aprendida entre item do fornecedor e produto','nfe_importacao':'XMLs recebidos','nfe_destinada':'Notas emitidas para o CNPJ, recebidas da SEFAZ','conta_corrente':'Contas bancárias e conta caixa','meio_pagamento':'Formas de pagamento','titulo':'Contas a pagar e a receber','extrato_importacao':'Arquivos de extrato lidos','extrato_lancamento':'Linhas do extrato','extrato_titulo':'Títulos ligados a uma linha do extrato'}),
('Controle interno',{'certificado_digital':'Certificado A1 cifrado; tem uma única linha','sefaz_sincronia':'Posição na fila da SEFAZ e próximo horário permitido; tem uma única linha','sefaz_consulta_chave':'Consultas por chave, para respeitar o limite por hora','outbox_mensagem':'Avisos a processar em segundo plano','inbox_mensagem':'Avisos já processados','chave_idempotencia':'Solicitações já executadas, para evitar repetição','schema_migration':'Scripts de banco aplicados'})]
usadas=set()
for gi,(g,ts) in enumerate(G,1):
    h(2,f'C.{gi}',g)
    for t,d in ts.items():
        usadas.add(t); lin=[]
        for c,ty,tam,nul in cols[t]:
            k=[]
            if c in pk.get(t,()): k.append('PK')
            if c in fk.get(t,{}): k.append('FK → '+fk[t][c])
            if c in dom.get(t,{}): k.append('Valores: '+', '.join(dom[t][c]))
            lin.append((c,tipo(ty,tam),'Sim' if nul=='NO' else 'Não','; '.join(k)))
        w(f'<div class="{"junto" if len(lin)<26 else ""}"><h4>{t}</h4><p class="cola">{d}.</p>'); tab(['Campo','Tipo','Obrig.','Chaves e valores'],lin,cls='dic',larg=[27,18,9,46]); w('</div>')
assert set(cols)-usadas=={'vw_saldo_conta'},set(cols)-usadas
p('A visão <b>vw_saldo_conta</b> calcula o saldo de cada conta corrente a partir do saldo inicial e dos títulos quitados.')
