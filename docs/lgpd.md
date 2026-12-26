# LGPD: o que o CashFood faz e o que cabe à casa

O programa ajuda a cumprir a [Lei 13.709/2018](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm), mas não garante o cumprimento sozinho. A casa é a **controladora** dos dados: decide para que os usa e responde por isso. Este documento não é parecer jurídico; peça a um advogado que o revise.

## Dados guardados

| De quem | Dados | Para quê | Base sugerida | Prazo no sistema |
|---|---|---|---|---|
| Cliente | Nome e telefone; CPF, e-mail e endereço, se informados | Atender e reconhecer no próximo pedido | Contrato | Enquanto for cliente. Sem compra há 2 anos, a gerência elimina em **Ajustes > Privacidade** |
| Quem recebe a entrega | Nome, telefone, endereço, ponto no mapa, comentário | Entregar | Contrato | 180 dias após a conclusão (`DIAS_ENDERECO`), apagado sozinho |
| Entregador | Nome, telefone, veículo, placa, turnos, acertos | Organizar e pagar | Contrato e obrigação legal | Prazos trabalhistas e fiscais |
| Entregador | Localização | Coordenar as saídas; mostrar ao cliente | Legítimo interesse | Só a última posição, até o fim do turno |
| Funcionário | Documentos, contrato e salário | Vínculo de trabalho | Contrato e obrigação legal | Prazos trabalhistas |
| Fornecedor | Cadastro e notas | Compras | Obrigação legal | Prazos fiscais |

Vendas, títulos e notas continuam depois da eliminação, sem identificar o cliente.

## O que o sistema garante

- RG, sexo e nascimento só existem na ficha de funcionário. As listas mostram o CPF pela metade.
- Localização: só no turno, só depois de o entregador ler o aviso, sem guardar trajeto.
- O cliente vê o entregador só com o pedido em rota, pelo primeiro nome. O link vale até 24 horas após a entrega.
- **Baixar os dados** e **Eliminar os dados** no cadastro, com registro de quem fez e quando.
- Aviso público em `/Privacidade`, ligado à tela de entrada, à do entregador e ao link do cliente.
- Os registros do servidor não levam o link do cliente, têm tamanho limitado e descartam o antigo.

## Com quem os dados são compartilhados

| Serviço | Recebe | Quando |
|---|---|---|
| OpenStreetMap | Endereço de internet do aparelho e região vista | Ao abrir um mapa. `MAPA_URL` troca o fornecedor |
| Google Maps | Coordenadas ou endereço da entrega | Quando o entregador toca em "Abrir rota" |
| WhatsApp | Telefone do cliente e o link do pedido | Quando a loja usa o botão de envio |
| AwesomeAPI | Só o CEP | Ao preencher um endereço |
| SEFAZ | CNPJ e certificado da casa | Na busca de notas |

Alguns desses serviços ficam fora do Brasil. Peça ao advogado que avalie a transferência internacional.

## O que a casa precisa fazer

1. Preencher e-mail ou telefone em **Ajustes > Estabelecimento**. É o contato para pedidos sobre dados. Empresa de pequeno porte pode ser dispensada de nomear encarregado, mas precisa manter esse canal ([Resolução CD/ANPD 2/2022](https://www.normasbrasil.com.br/norma/resolucao-2-2022_426801.html)).
2. Conversar com os entregadores antes de usar o mapa e documentar por que a localização é necessária. O botão "Li e entendi" prova que o aviso foi mostrado; não é consentimento.
3. Conferir a identidade de quem pede para ver ou eliminar dados.
4. Dar um usuário a cada pessoa e inativar quem sai.
5. Usar uma rede Wi-Fi da equipe, separada da dos clientes. Na rede local, o sistema responde sem HTTPS.
6. Guardar cópias de segurança em lugar protegido. O CashFood faz uma por dia e mantém as 10 mais novas, **sem cifrar**: use disco cifrado (BitLocker, FileVault ou LUKS), também no pendrive, e apague as que copiou para outros lugares. **Uma cópia restaurada traz de volta o que foi eliminado:** repita as eliminações feitas depois dela.
7. Não anotar saúde, religião ou opiniões em campos de observação.
8. Apagar os arquivos de dados baixados depois de entregá-los.

## Se houver vazamento

Troque as senhas, guarde os registros e anote o que vazou, de quem e quando. Se houver risco relevante para as pessoas, avise a ANPD e os atingidos em 3 dias úteis; o prazo dobra para agentes de pequeno porte. Guarde o registro do incidente por pelo menos 5 anos ([Resolução CD/ANPD 15/2024](https://www.normasbrasil.com.br/norma/resolucao-15-2024_458235.html)).
