<p align="center">
  <img src="docs/imagens/logo.png" width="128" alt="Logo do Xerife Dock">
</p>

<h1 align="center">Xerife Dock</h1>

<p align="center">
  <b>Deixe o Windows 10 e 11 com a cara dos Macs atuais.</b><br>
  Dock, barra superior, Launchpad, Spotlight, Central de Controle, notificações, widgets e muito mais, tudo em português e gratuito.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/vers%C3%A3o-1.4.0-0A84FF?style=for-the-badge" alt="Versão 1.4.0">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-2B2B2B?style=for-the-badge&logo=windows" alt="Windows 10 e 11">
  <img src="https://img.shields.io/badge/idioma-pt--BR-34C759?style=for-the-badge" alt="Português do Brasil">
  <img src="https://img.shields.io/badge/pre%C3%A7o-gr%C3%A1tis-FF9500?style=for-the-badge" alt="Grátis">
</p>

<p align="center">
  <a href="../../releases/latest/download/XerifeDock-Instalador.exe"><b>⬇ Baixar o instalador</b></a> &nbsp;·&nbsp;
  <a href="../../releases/latest/download/XerifeDock-Portatil.zip"><b>⬇ Baixar a versão portátil</b></a> &nbsp;·&nbsp;
  <a href="https://www.youtube.com/@xerifetech">▶ Canal Xerife Tech</a>
</p>

![Área de Trabalho com o Xerife Dock: barra superior transparente, widgets, avisos e o Dock](docs/imagens/01-area-de-trabalho.png)

---

## Sumário
- [O que é](#o-que-é)
- [Download e instalação](#download-e-instalação)
- [Tour com imagens](#tour-com-imagens)
- [Todos os recursos](#todos-os-recursos)
- [Atalhos](#atalhos)
- [Como foi construído](#como-foi-construído)
- [Compilar a partir do código](#compilar-a-partir-do-código)
- [Estrutura do projeto](#estrutura-do-projeto)
- [Segurança e privacidade](#segurança-e-privacidade)
- [Perguntas frequentes](#perguntas-frequentes)
- [Licença e créditos](#licença-e-créditos)

---

## O que é

O **Xerife Dock** é um programa para Windows que traz a experiência do macOS (Sequoia e Tahoe) para o seu PC, sem trocar o sistema e sem mexer em arquivos do Windows:

- um **Dock** de verdade, com ampliação ao passar o mouse, pulo ao abrir app e animação **gênio** ao minimizar;
- uma **barra superior** transparente, que reage ao papel de parede e às janelas;
- **Launchpad**, **Spotlight**, **Mission Control**, **Central de Controle** e **Central de Notificações**;
- **widgets** na Área de Trabalho, **Stage Manager**, **Mesas**, **protetor de tela** com relógio grande;
- **56 temas de papel de parede** originais (claro e escuro, dinâmicos pelo sol), **protetor de tela em movimento**, **cursor preto** e **ícones** desenhados no estilo Mac.

Tudo é desenhado do zero: nenhum ícone, imagem ou código da Apple foi usado.

---

## Download e instalação

| | Arquivo | Para quem |
|---|---|---|
| 🧩 **Instalador** | [`XerifeDock-Instalador.exe`](../../releases/latest/download/XerifeDock-Instalador.exe) | Instala só para o seu usuário (sem pedir administrador), cria atalho e opção de **iniciar com o Windows**. |
| 📦 **Portátil** | [`XerifeDock-Portatil.zip`](../../releases/latest/download/XerifeDock-Portatil.zip) | Descompacte em qualquer pasta ou pendrive e abra o `XerifeDock.exe`. As configurações ficam na pasta `dados`. |

**Os dois já vêm completos**:
- os **112 papéis de parede em 4K** (56 temas, claro e escuro) e os 3 vídeos do protetor em movimento;
- o **instalador oficial do .NET Framework 4.8** da Microsoft, usado só em Windows 10 antigos que ainda não têm esse componente.

Não precisa baixar mais nada.

**Requisitos:** Windows 10 (1809 ou mais novo, para todos os recursos) ou Windows 11, de 64 ou 32 bits.

> **Aviso do SmartScreen:** como o programa não tem assinatura digital paga, o Windows pode mostrar "O Windows protegeu o computador". Clique em **Mais informações › Executar assim mesmo**.

**Primeira execução:** aparece a tela de boas-vindas para escolher:
- iniciar com o Windows;
- ocultar a barra de tarefas;
- mostrar a barra superior;
- a posição do Dock;
- o tema.

Tudo pode ser mudado depois em **botão direito no Dock › Configurações do Xerife Dock**.

---

## Tour com imagens

### Barra superior, widgets e notificações
A barra superior fica **transparente** sobre o papel de parede e troca a cor do texto (branco ou preto) conforme a imagem. Quando uma janela é maximizada, ela vira vidro.

Os avisos chegam em **banners de vidro** no canto superior direito. Os widgets ficam presos na Área de Trabalho, atrás das janelas.

![Widgets de clima, relógio, calendário e sistema](docs/imagens/13-widgets.png)

### Central de Notificações
Clique no relógio para abrir. Os avisos ficam agrupados por app e o calendário do mês fica logo abaixo.

Os avisos dos outros apps aparecem aqui também: WhatsApp, e-mail, Discord e o próprio Windows.

![Central de Notificações](docs/imagens/02-central-de-notificacoes.png)

### Central de Controle
Ela traz:
- Wi-Fi com lista de redes;
- Bluetooth, que liga e desliga de verdade;
- Foco, Modo Escuro, Captura e Gravação de Tela, Espelhar, Luz Noturna, Celular e Temporizador;
- brilho, volume e o módulo "Tocando agora".

Você escolhe quais controles aparecem e em que ordem.

![Central de Controle](docs/imagens/03-central-de-controle.png)

### Launchpad
Todos os apps instalados, em páginas que deslizam, com busca, pastas e arrastar para reorganizar. Também dá para ver **por categoria**, como o "Apps" do macOS Tahoe.

![Launchpad com todos os apps](docs/imagens/04-launchpad.png)
![Launchpad por categoria](docs/imagens/07-launchpad-categorias.png)

### Spotlight (Alt+Espaço)
Busca apps e arquivos, faz contas, converte unidades e roda **ações rápidas**. Tem filtros (Ctrl+1 a 5) e códigos curtos, por exemplo:
- `ms` silencia o som;
- `np` liga o Não Perturbe;
- `timer 5 min` inicia um temporizador.

![Spotlight com ações rápidas](docs/imagens/08-spotlight-acoes.png)
![Spotlight criando um temporizador](docs/imagens/09-spotlight-temporizador.png)

### Mission Control e Mesas (Alt+F3)
Mostra todas as janelas ao vivo. No topo ficam as **Mesas** (as áreas de trabalho virtuais do Windows):
- clique numa Mesa para trocar;
- "+" cria uma Mesa nova;
- botão direito fecha a Mesa atual.

![Mission Control com as Mesas](docs/imagens/06-mission-control.png)

### Menu da Área de Trabalho
O botão direito no espaço vazio da Área de Trabalho abre um menu no estilo do Finder, com Nova Pasta, Colar, Papel de Parede, Widgets, Visualizar e Terminal.

Shift + botão direito continua abrindo o menu original do Windows.

![Menu do botão direito da Área de Trabalho](docs/imagens/05-menu-da-area-de-trabalho.png)

### Estilos de ícone (macOS Tahoe)
Padrão, Escuro, Transparente ou Tingido com a cor de destaque. Vale para o Dock, o Launchpad, o Spotlight e os avisos.

![Os quatro estilos de ícone](docs/imagens/11-estilos-de-icone.png)

### Protetor de tela
Papel de parede desfocado com data e relógio grandes, como a tela de bloqueio do Mac. Ele não liga se houver vídeo ou música tocando.

![Protetor de tela com relógio grande](docs/imagens/12-protetor-de-tela.png)

### Configurações
Tudo em português, organizado em páginas como os Ajustes do macOS.

| | |
|---|---|
| ![Aparência](docs/imagens/10-config-1.png) | ![Notificações e Foco](docs/imagens/10-config-2.png) |
| ![Central de Controle](docs/imagens/10-config-3.png) | ![Barra superior](docs/imagens/10-config-4.png) |
| ![Área de Trabalho](docs/imagens/10-config-5.png) | ![Janelas](docs/imagens/10-config-6.png) |

---

## Todos os recursos

<details open>
<summary><b>Dock</b></summary>

- **Ampliação ao passar o mouse:** o ícone sob o cursor fica parado e o Dock cresce para os lados, a 60 fps.
- **Clique:** abre o app, traz a janela para a frente ou minimiza com a animação **gênio** (ou escala).
- **Clicar e segurar:** prévia ao vivo das janelas do app.
- **Botão do meio:** abre uma nova janela do app.
- **Indicadores:** bolinha de app aberto, pulo ao abrir e bolinha vermelha quando o app pede atenção.
- **Arrastar:**
  - para os lados reorganiza os ícones;
  - para fora remove o ícone;
  - soltar uma pasta cria uma **pilha** (Downloads já vem pronta);
  - soltar um arquivo **em cima de um app** abre o arquivo com ele;
  - soltar em cima da **Lixeira** manda para a Lixeira.
- **Apps recentes:** os últimos três apps fechados ficam ao lado dos abertos.
- **Pilhas com cor e símbolo:** botão direito › Cor da pasta (8 cores) e Adicionar símbolo (emoji ou letras).
- **Ocultar automaticamente** quando uma janela cobre o Dock. Em jogos e vídeos em tela cheia, ele some.
- **Posição:** embaixo, à esquerda ou à direita.
- **Vários monitores:** o Dock passa para a tela em que você encosta o mouse na borda.
- **Lixeira** cheia ou vazia, com som ao esvaziar.
</details>

<details>
<summary><b>Barra superior</b></summary>

- **Fundo:** transparente (reage ao papel de parede e às janelas maximizadas), vidro ou sólido.
- **Menu do sistema:** Sobre, Configurações, Forçar Encerrar, Suspender, Reiniciar, Desligar e Bloquear.
- **Nome do app ativo** e menus Arquivo, Editar, Visualizar, Janela e Ajuda, que enviam os atalhos certos para o app.
- **Menu Janela:** metades, quartos, preencher, centralizar e Mission Control.
- **Itens personalizáveis:** atividades ao vivo, bandeja do Windows (⌃), busca, Tocando agora, Foco, Wi-Fi, bateria (com gráfico) e som.
- **Atividades ao vivo:** temporizador, cronômetro e downloads em andamento.
- **Uma barra por monitor.**
</details>

<details>
<summary><b>Notificações e Foco</b></summary>

- **Banners** de vidro empilhados, com clique para abrir, arrastar para dispensar e tempo ajustável.
- **Avisos dos outros apps:** lidos da Central de Notificações do Windows. Apagar no Dock apaga no Windows também.
- **Avisos do próprio Dock:** temporizador, download concluído e bateria fraca.
- **Modos de Foco:** Não Perturbe, Trabalho, Jogo, Dormir e Pessoal. Com Foco ligado:
  - os avisos vão direto para a Central, sem banner;
  - opcionalmente os avisos do Windows também são silenciados;
  - opcionalmente carrega o perfil com o mesmo nome.
</details>

<details>
<summary><b>Launchpad, Spotlight e Mission Control</b></summary>

- **Launchpad:**
  - páginas com arrastar, roda do mouse e setas;
  - busca enquanto digita;
  - pastas, inclusive criadas soltando um app sobre outro;
  - reorganizar, ver por categoria e desinstalar.
- **Spotlight:**
  - busca apps e arquivos (índice de pesquisa do Windows);
  - calculadora e conversões ("10 km em mi", "30 c em f");
  - ações rápidas, filtros e temporizador;
  - histórico da área de transferência (Alt+V), guardado só na memória.
- **Mission Control:** todas as janelas ao vivo e as Mesas no topo.
- **Quick Look:** tecla Espaço num arquivo selecionado no Explorador mostra a prévia.
</details>

<details>
<summary><b>Área de Trabalho e janelas</b></summary>

- **Widgets:** relógio analógico, calendário, sistema (processador, memória, bateria ou disco) e clima. O clima vem do serviço gratuito Open-Meteo.
- **Stage Manager:** as janelas fora de uso ficam em miniaturas ao vivo na lateral.
- **Encaixe ao arrastar (Sequoia):**
  - leve a janela até a borda (metade), a um canto (quarto) ou ao topo (preencher);
  - uma prévia de vidro mostra onde ela vai ficar;
  - pelo teclado: Ctrl+Alt+setas.
- **Cantos ativos:** cada canto pode abrir Launchpad, Mission Control, Spotlight, Notificações, protetor de tela, mostrar a mesa ou bloquear.
- **Protetor de tela** com relógio grande.
- **Menu do botão direito** estilo Finder.
</details>

<details>
<summary><b>Aparência</b></summary>

- **Tema:** automático, claro ou escuro.
- **Vidro:** líquido (macOS recente) ou clássico, com **8 cores de destaque**.
- **Ícones desenhados no estilo Mac:**
  - Arquivos, Ajustes, Calculadora, Notas, Terminal, Fotos, Câmera, Mail, Paint, Música, Gravador, Mapas, Clima e Captura;
  - **Calendário e Relógio vivos**, que mostram o dia e a hora.
- **Estilos de ícone:** Padrão, Escuro, Transparente e Tingido.
- **Ícones estilo Mac nas pastas do Windows:** Documentos, Downloads, Imagens, Músicas, Vídeos, Lixeira e Este Computador. Dá para voltar ao normal.
- **56 temas de papel de parede originais**, cada um em versão clara e escura. A versão pode seguir o tema ou o sol (dinâmico), e dá para usar fotos de uma pasta sua.
- **Cursor preto estilo Mac** (opcional).
- **Efeitos sonoros** discretos.
- **Modo leve** para PCs mais simples.
</details>

<details>
<summary><b>Sistema</b></summary>

- **Escala automática** para 1080p, 1440p, 4K, 8K, ultrawide (21:9 e 32:9) e qualquer escala do Windows.
- **Atalhos personalizáveis.**
- **Perfis de configuração**, por exemplo "Trabalho" e "Jogos".
- **Exportar e importar** as configurações.
- **Barra de tarefas** do Windows travada oculta (opcional), com a bandeja acessível pelo ⌃.
- **Iniciar com o Windows.**
- **Vigia de segurança:** se o Dock fechar de repente, a barra de tarefas e os ajustes do Windows voltam ao normal sozinhos.
- **Pouco consumo:** cerca de 0,1% do processador parado e memória devolvida ao Windows quando o Dock não está em uso.
</details>

---

## Atalhos

| Atalho | Ação |
|---|---|
| **Alt+Espaço** | Spotlight |
| **Alt+F1** | Launchpad |
| **Alt+F3** | Mission Control |
| **Alt+V** | Histórico da área de transferência |
| **Ctrl+Alt+← / →** | Encaixar a janela na metade esquerda / direita |
| **Ctrl+Alt+↑ / ↓** | Preencher a tela / centralizar |
| **Espaço** (no Explorador) | Quick Look |
| **Ctrl+Q** (opcional) | Encerrar o app da frente, como Cmd+Q |

Os quatro primeiros podem ser trocados em **Configurações › Atalhos e cantos**.

**Comandos de linha:**
- `--sair`, `--config`, `--launchpad`, `--spotlight`, `--mission`;
- `--notificacoes`, `--central`, `--protetor`, `--area-transferencia`, `--bandeja`;
- `--icones-usuario on|off`, `--desinstalar`.

---

## Como foi construído

O Xerife Dock é um programa **C# 5 + WPF** sobre o **.NET Framework 4.8**, o que já vem dentro do Windows 10/11. Por isso o `.exe` tem menos de 1 MB e abre em cerca de 1 segundo.

Ele é compilado com o `csc.exe` que vem no próprio Windows, sem Visual Studio e sem SDK.

### As peças principais

| Parte | Como funciona |
|---|---|
| **Dock** | Janela WPF transparente que só desenha os ícones. O fundo de vidro é uma janela separada, numa thread própria, com o desfoque nativo do Windows (`SetWindowCompositionAttribute`) e cantos via `SetWindowRgn`. Assim, redimensionar o vidro nunca trava a animação. |
| **Animação a 60 fps** | Um laço em `CompositionTarget.Rendering` com suavização exponencial por tempo, que só roda enquanto há movimento. Cada quadro custa cerca de 0,15 ms. |
| **Efeito gênio** | Miniaturas ao vivo do DWM (`DwmRegisterThumbnail`) fatiadas em 28 faixas e deformadas em funil. Roda numa thread dedicada, sincronizada com `DwmFlush`. A animação de minimizar do Windows é desligada só durante a sessão. |
| **Apps abertos** | `EnumWindows` + o AppUserModelID de cada janela (`SHGetPropertyStoreForWindow`), o mesmo critério da barra de tarefas. Ícones em 256 px pelo `IShellItemImageFactory`. |
| **Ícones estilo Mac** | Recorte em superelipse (o "squircle" da Apple), sombra suave e cache em disco. Os ícones próprios são desenhados em código com `DrawingVisual`. Os estilos Escuro, Transparente e Tingido são filtros por pixel. |
| **Reserva de espaço** | `SHAppBarMessage` (AppBar), o mesmo mecanismo da barra de tarefas, para janelas maximizadas não ficarem atrás do Dock e da barra. |
| **Barra superior reativa** | Mede o brilho médio do papel de parede atrás dela (`StretchBlt` em modo HALFTONE) para escolher texto branco ou preto, e verifica se alguma janela encosta nela. |
| **Notificações** | `UserNotificationListener` (WinRT) lê a Central de Notificações do Windows. Os banners são janelas WPF que não roubam o foco. |
| **Tocando agora** | `GlobalSystemMediaTransportControlsSessionManager` (WinRT), com capa, pausar e pular. |
| **Bluetooth** | `Windows.Devices.Radios` (WinRT). |
| **Encaixe ao arrastar** | `SetWinEventHook` (início e fim de mover janela) + prévia animada. O encaixe do Windows fica desligado só na sessão (`SPI_SETDOCKMOVING`). |
| **Menu da Área de Trabalho** | Gancho de mouse de baixo nível. Só intercepta o botão direito no espaço vazio da mesa (`LVM_HITTEST` na lista de ícones do Explorador). |
| **Spotlight** | Índice de pesquisa do Windows por OLE DB (`Search.CollatorDSO`), `DataTable.Compute` para as contas e conversões próprias. |
| **Papéis de parede** | Desenhados em código: gradientes em baixa resolução com desfoque, ampliados e com brilho e granulação. Exportados em 4K. |
| **Cursor** | Arquivos `.cur` gerados em vários tamanhos e aplicados pelo registro + `SPI_SETCURSORS`, com cópia do cursor original. |
| **Segurança** | Um processo "vigia" (`--vigia`) espera o Dock fechar. Se algo ficou alterado (barra de tarefas, animação, encaixe, avisos do Windows), ele desfaz. |

As integrações com o Windows 10/11 usam os metadados `.winmd` que já vêm em `C:\Windows\System32\WinMetadata`. Em Windows mais antigos, essas partes simplesmente se desligam.

---

## Compilar a partir do código

1. Baixe ou clone este repositório.
2. Coloque o instalador offline do .NET Framework 4.8 em `redist\NDP48-x86-x64-AllOS-ENU.exe`. Ele não fica no repositório por ser um arquivo da Microsoft de 115 MB; baixe em <https://go.microsoft.com/fwlink/?linkid=2088631>.
3. Rode `compilar.bat`.

Em `bin\` saem os três arquivos:
- `XerifeDock.exe`, o programa;
- `XerifeDock-Instalador.exe`, que já leva o programa, os papéis de parede e o .NET 4.8;
- `XerifeDock-Portatil.zip`.

`compilar-net8.bat` gera uma versão alternativa em .NET 8, que precisa do SDK.

Os papéis de parede da pasta `Papeis de Parede (4K)` podem ser gerados de novo com:

```
bin\XerifeDock.exe --gerar-papeis "Papeis de Parede (4K)" 3840 2160
```

---

## Estrutura do projeto

```
Xerife Dock/
├─ src/                    código do programa (~11.600 linhas, 36 arquivos)
│  ├─ App.cs               início, instância única, linha de comando, requisitos
│  ├─ Dock.cs              o Dock: layout, animação, ocultar, menus, pilhas, recentes
│  ├─ GlassWindow.cs       vidro do Dock numa thread própria
│  ├─ WindowFx.cs          efeito gênio / escala ao minimizar e restaurar
│  ├─ MenuBar.cs           barra superior reativa, menus, itens, atividades
│  ├─ ControlCenter.cs     Central de Controle personalizável
│  ├─ Avisos.cs            notificações, banners, Foco, temporizador, downloads
│  ├─ Launchpad.cs         Launchpad: páginas, pastas, reorganizar, categorias
│  ├─ AppCatalog.cs        lista de apps instalados, pastas e categorias
│  ├─ Spotlight.cs         Spotlight, ações rápidas, área de transferência
│  ├─ Expose.cs            Mission Control e Mesas
│  ├─ Stage.cs             Stage Manager e Mesas (áreas virtuais)
│  ├─ Widgets.cs           widgets da Área de Trabalho e clima
│  ├─ Janelas.cs           encaixe ao arrastar, protetor de tela, menu da mesa
│  ├─ Pastas.cs            estilos de ícone, pastas coloridas, ícones do Windows
│  ├─ IconStyle.cs         ícones no formato Mac (squircle) e cache
│  ├─ DrawnIcons.cs        ícones desenhados em código
│  ├─ Wallpapers*.cs, Vividos.cs, Paisagens.cs   os papéis de parede
│  ├─ Cursors.cs           cursor preto estilo Mac
│  ├─ Midia.cs             Tocando agora e efeitos sonoros
│  ├─ SettingsWindow.cs    tela de Configurações
│  ├─ Shell.cs             janelas abertas, AppBar, barra de tarefas, configurações
│  ├─ Native.cs            chamadas ao Windows (Win32, DWM)
│  └─ …                    tema, atalhos, segurança, extras
├─ setup/Instalador.cs     o instalador (WPF), com .NET 4.8 e papéis embutidos
├─ assets/                 ícone do programa
├─ Papeis de Parede (4K)/  112 papéis prontos (56 temas × claro/escuro) + 3 vídeos
├─ docs/imagens/           as imagens desta página
├─ compilar.bat            compila tudo com o csc.exe do Windows
├─ LEIA-ME.md              manual completo em português
└─ LICENCA.txt             licença de uso
```

---

## Segurança e privacidade

- **Sem administrador:** roda sem pedir permissão de administrador. A única exceção, opcional, é trocar o ícone de pasta em todo o Windows.
- **Sem conta e sem rastreamento:** não pede conta e não envia dados. A única conexão é a do widget de clima (só o nome da cidade, para a Open-Meteo), quando ele está ligado. O aviso de atualização também se conecta, mas só se você configurar um link.
- **Área de transferência:** o histórico fica **só na memória**. Ele ignora o que os gerenciadores de senha marcam como sigiloso.
- **Tudo é reversível:** barra de tarefas, cursor, papel de parede, ícones de pasta, encaixe e avisos voltam ao normal ao desligar a opção ou sair do Dock.
- **Código aberto** neste repositório, para qualquer um conferir.

---

## Perguntas frequentes

**Funciona no Windows 10?**
Sim. No Windows 10, os painéis usam fundo sólido no lugar do vidro do Windows 11. "Tocando agora" e notificações dos outros apps precisam do Windows 10 1809 ou mais novo.

**Pesa no PC?**
Não. Parado, ele usa cerca de 0,1% do processador. Em PCs mais fracos, ligue o **Modo leve**.

**E nos jogos?**
Em tela cheia, o Dock e a barra se escondem sozinhos.

**Como desinstalar?**
- Versão instalada: Configurações do Windows › Aplicativos instalados › Xerife Dock.
- Versão portátil: feche pelo menu do Dock e apague a pasta.

**É da Apple?**
Não. É um projeto independente; veja a licença abaixo.

---

## Licença e créditos

**Gratuito, com venda proibida.** Pode usar e compartilhar sem modificar, mantendo o crédito. Veja [`LICENCA.txt`](LICENCA.txt).

O Xerife Dock **não é afiliado à Apple Inc.** "macOS", "Mac", "Launchpad", "Spotlight", "Mission Control" e "Quick Look" são marcas da Apple Inc., citadas só para descrever o estilo. Os ícones, papéis de parede e o visual são criações próprias.

<p align="center">
  <img src="docs/imagens/logo.png" width="48" alt=""><br>
  <b>Criado por Xerife Tech</b><br>
  <a href="https://www.youtube.com/@xerifetech">youtube.com/@xerifetech</a>
</p>
