<p align="center"><img src="src/Arca/Assets/arca.png" width="96" alt="Arca"></p>

<h1 align="center">Arca</h1>
<p align="center">Cofre de documentos para o Windows 11. Acha seus documentos no PC, separa por pessoa e por tipo e avisa quando algo vai vencer.</p>

<p align="center"><img src="docs/telas/cofre.jpg" width="900" alt="Arca: cofre com as pastas de cada pessoa"></p>

## Telas

<table>
<tr>
<td width="50%"><img src="docs/telas/procurar.jpg" alt="Procurar no PC"><br><b>Procurar no PC</b>: acha os documentos, dá nome e mostra para onde cada um vai.</td>
<td width="50%"><img src="docs/telas/pasta.jpg" alt="Pasta de documentos"><br><b>Pastas</b>: documentos com tipo, cor e prazo, em ordem de vencimento.</td>
</tr>
<tr>
<td width="50%"><img src="docs/telas/visualizar.jpg" alt="Visualizar dentro do app"><br><b>Visualizar</b>: abre o documento num painel, sem sair do app.</td>
<td width="50%"><img src="docs/telas/vencendo.jpg" alt="Vencendo"><br><b>Vencendo</b>: o que está atrasado e o que vence nos próximos dias.</td>
</tr>
</table>

<sub>Imagens com dados fictícios.</sub>

## Como funciona

- **Abre com o Windows Hello.** A janela de segurança do próprio Windows pede o PIN, a digital ou o rosto. Sem o Hello configurado, aparece a janela "Segurança do Windows" com a senha da conta. Nenhuma senha nova.
- **Procura no PC** (Documentos, Downloads, Área de Trabalho, Imagens, OneDrive e pendrives) por RG, CNH, CPF, comprovantes de residência, boletos, IPTU, IPVA, notas fiscais, garantias, contratos, escrituras, seguros, exames e holerites. Lê PDF, Word e fotos com o reconhecimento de texto do Windows.
- **Separa sozinho** por pessoa (nome escrito no documento ou pastas como "Pai" e "Mãe") e por categoria. Antes de guardar dá para trocar o destino de qualquer documento.
- **Avisa o que vence**: documentos, boletos, seguros e garantias. A notificação chega mesmo com o app fechado (tarefa agendada "Arca Avisos").
- **Originais**: depois de guardar, pergunta se os arquivos do Windows vão para a Lixeira ou ficam onde estão.
- **Nome pelo conteúdo**: cada documento ganha um nome que diz o que é, o assunto e de onde vem ("Certificado – Bubble Avançado – NoCode StartUp").
- **Visualizar dentro do app**: PDF, fotos e Word abrem num painel lateral.
- **Baixar tudo (.zip)** com as mesmas pastas do cofre: `Pessoa\Categoria\arquivo`.
- **Atualização automática**: o Arca procura versões novas nos [Releases](https://github.com/kevincaldini/arca/releases), baixa e avisa no menu.

## Instalar

Baixe o `Arca-Instalador-X.Y.Z.exe` mais novo em [Releases](https://github.com/kevincaldini/arca/releases) e rode. Precisa do Windows 10 ou 11, 64 bits; o instalador baixa o .NET 10 Desktop Runtime se faltar.

Os arquivos ficam em `%LOCALAPPDATA%\Arca`, criptografados com AES-GCM. A chave é protegida pela conta do Windows (DPAPI), então só abre na mesma conta.

## Notas de atualização

Veja o [CHANGELOG.md](CHANGELOG.md) ou, no Arca, **Configurações > Notas de atualização**.

## Para quem programa

- C# / WPF, .NET 10 (`src/Arca`)
- Leitura de PDF com [PdfPig](https://github.com/UglyToad/PdfPig) (Apache-2.0); OCR com `Windows.Media.Ocr`
- Notificações com Microsoft.Toolkit.Uwp.Notifications
- Instalador com NSIS (`installer/arca.nsi`)
- `./build.sh` gera `publish/Arca.exe` e `installer/Arca-Instalador-X.Y.Z.exe` (precisa do .NET SDK 10 e do `makensis`). `./build.sh teste` gera o instalador de teste.
