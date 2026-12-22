# Notas de atualização

## 1.0.1
- Segurança: a atualização automática só aceita um instalador cujo código SHA-256 bate com o que o GitHub informa. Ele é conferido logo depois de baixar e de novo logo antes de rodar como administrador, travado para não ser trocado no meio.
- Segurança: o instalador só roda o .NET 10 Desktop Runtime baixado se ele tiver a assinatura digital da Microsoft, e o baixa numa pasta que só administrador altera.
- O instalador da atualização agora fica em %LOCALAPPDATA%\Arca-atualizacao e é apagado ao desinstalar.

## 1.0.0
- Primeira versão do Arca: um cofre de documentos para o Windows.
- Abre com o Windows Hello (PIN, digital ou rosto), a mesma janela de segurança do Windows. Sem senha nova.
- Procura no PC documentos pessoais (RG, CNH, CPF, certidões, título de eleitor, reservista, cartão do SUS, PIS, carteira profissional, RNM, carteira de estudante), certificados de cursos, históricos escolares, declarações de matrícula, multas, comprovantes de Pix, extratos, ASO, férias, comprovantes de residência, boletos, IPTU, IPVA, notas fiscais, garantias, contratos, escrituras, seguros, exames e holerites. Lê PDF, Word e fotos (com o reconhecimento de texto do próprio Windows).
- Separa sozinho por pessoa (pelo nome de quem já está no cofre escrito em qualquer parte do documento, como "Certificamos que Kevin...", pelo nome escrito no documento ou por pastas como "Pai" e "Mãe") e pelo assunto: Pessoais, Casa, Veículos, Contas, Seguros, Garantias, Contratos, Saúde, Educação, Viagens e Trabalho e impostos. Um seguro de moto vai para Veículos, um contrato de aluguel vai para Casa.
- Avisa o que está vencendo: documentos, boletos, seguros e garantias, com notificação do Windows mesmo com o app fechado.
- Documentos novos vão para a pasta que você já usa para aquele tipo. Documentos que estavam sem dono vão para a pessoa cujo nome aparece neles.
- Na revisão do que foi achado, tudo já vem marcado, com um botão para selecionar ou desmarcar tudo. Cada documento mostra o nome real do arquivo e a pasta de onde veio, com um botão para abrir o local no Windows.
- Depois de guardar, pergunta se exclui os originais do Windows (vão para a Lixeira) ou mantém.
- Dá nome aos documentos pelo que está escrito neles e pelo nome do arquivo: o que é, o assunto e de onde vem, como "Certificado – Bubble Avançado – NoCode StartUp", "Seguro da moto – Suhai – 2024", "Conta de luz – Enel – Março 2024" ou "Imposto de renda 2024 (ano-base 2023)". Vale para os novos e para os que já estão no cofre. Dá para voltar ao nome original pelo botão direito.
- Dá para criar uma pessoa à mão: botão "+" ao lado de Pessoas, no menu, ou "Nova pessoa" na tela inicial do cofre.
- Arquivos escolhidos pelo botão "Adicionar" também ganham nome, tipo e ícone pelo conteúdo (ou pelo nome do arquivo, quando não dá para ler).
- Nome e tipo de qualquer documento podem ser editados à mão pelo lápis que aparece ao passar o mouse.
- Dentro das pastas, dá para ordenar por vencimento, nome, tipo, extensão ou data, em ordem crescente ou decrescente (números em ordem natural: 2 antes de 10).
- Clicar num documento mostra ele dentro do app, num painel que entra da direita (PDF, fotos e Word). O botão com a seta continua abrindo no programa do Windows.
- Rolagem suave em todas as listas, igual à do Vitals.
- Pastas e pessoas podem ser renomeadas (botão direito ou o lápis ao lado do nome da pasta), e toda pasta pode ter subpastas (botão "Nova subpasta" dentro da pasta).
- Dá para arrastar um documento e soltar em outra pasta, tanto nas pastas do menu ao lado quanto nos cartões de pasta. Também dá para soltar arquivos do Windows direto numa pasta.
- O tipo de cada documento (CPF, Certidão, Boleto...) pode ser trocado à mão pelo botão direito, em "Tipo do documento". Dá para criar tipos novos e mudar o nome e a cor de qualquer tipo, escolhendo entre 20 cores.
- Atualização automática pelo GitHub: o Arca baixa a versão nova e avisa no menu ao lado. Em Configurações dá para procurar na hora ou desligar.
- Baixar tudo em .zip, já organizado com as mesmas pastas do cofre. Também dá para baixar uma pasta ou uma pessoa.
- Tudo fica criptografado e preso à sua conta do Windows. Bloqueia sozinho quando o PC fica parado ou quando o Windows é bloqueado.
