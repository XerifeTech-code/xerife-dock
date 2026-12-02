# Xerife Dock 1.2

Dock, barra superior, Launchpad, Spotlight, Mission Control e Quick Look no estilo dos Macs atuais, para Windows 10 e 11. É gratuito, leve e todo em português.

Criado por **Xerife Tech** · [youtube.com/@xerifetech](https://www.youtube.com/@xerifetech)

## Correções da versão 1.2.1

- Cantos da dock perfeitamente arredondados em todos os PCs: o vidro desfocado não deixa mais um quadrado escuro (sombra) passando para fora dos cantos.
- Com os "Efeitos de transparência" do Windows desligados, a dock usa um fundo sólido arredondado em vez de um bloco preto.

## Novidades da versão 1.2 (macOS Sequoia e Tahoe)
- **Notificações estilo macOS:** banners de vidro no canto superior direito e Central de Notificações nova (clique no relógio), com os avisos dos outros apps (WhatsApp, e-mail, Windows…) agrupados por app.
- **Foco:** Não Perturbe, Trabalho, Jogo, Dormir e Pessoal. Opcionalmente silencia os avisos do Windows e troca para o perfil do mesmo nome.
- **Central de Controle personalizável:** Bluetooth de verdade (liga/desliga), Foco, Gravar Tela, Celular, Temporizador, Protetor de Tela e "Tocando agora".
- **Itens da barra superior personalizáveis** e **atividades ao vivo**: temporizador, cronômetro e downloads em andamento.
- **Estilos de ícone** (Padrão, Escuro, Transparente e Tingido) e **pastas coloridas com símbolo** no Dock.
- **Ícones estilo Mac nas pastas do Windows** (Documentos, Downloads, Lixeira, Este Computador…), com volta ao normal.
- **Encaixe de janelas ao arrastar** com prévia (Sequoia) e atalhos Ctrl+Alt+setas.
- **Launchpad por categoria** (como o "Apps" do Tahoe).
- **Spotlight:** filtros (Ctrl+1…5), códigos curtos ("ms" silencia, "np" Não Perturbe…) e "timer 5 min".
- **Papel de parede por horário**, **protetor de tela** com relógio grande e **menu do botão direito da Área de Trabalho** estilo Finder.
- **Menus** mais arredondados e com submenus.

## Novidades da versão 1.1
- **Barra superior transparente e reativa**, como no macOS: sem fundo sobre o papel de parede, com o texto branco ou preto conforme a imagem. Quando uma janela é maximizada, a barra vira vidro.
- **Vidro líquido** (estilo do macOS recente) no Dock e nos painéis, e **cor de destaque** à escolha.
- **Tocando agora** na barra: capa, pausar e pular faixa de qualquer app (Windows 10 1809 ou mais novo).
- **Widgets na Área de Trabalho:** relógio, calendário, sistema e clima.
- **Stage Manager** e **Mesas** (áreas de trabalho virtuais) no Mission Control.
- **Vários monitores:** uma barra por tela, e o Dock passa para a tela em que o mouse encosta na borda.
- **Dock:** apps recentes, soltar arquivo em cima de um app (abre com ele) ou da Lixeira (apaga), e efeitos sonoros.
- **Launchpad:** arrastar para reorganizar, criar pasta soltando um app sobre outro e desinstalar.
- **Spotlight:** ações rápidas e histórico da área de transferência (Alt+V).
- **Atalhos personalizáveis**, **perfis** de configuração e menos memória em uso.

## Requisitos (já incluídos)
- **Windows 10 ou 11**, de 64 ou 32 bits.
- **.NET Framework 4.8**: já vem dentro do Windows 10 (versão 1903 ou mais nova, de 2019 em diante) e do Windows 11. Para Windows 10 mais antigos, o **instalador oficial da Microsoft já vem junto**, no instalador e na pasta `componentes` da versão portátil. Ele só é instalado se faltar.
- **Nada mais é necessário:** sem SDK, sem DirectX extra e sem Visual C++. O desenho usa o DirectX que já faz parte do Windows.

## Instalar ou usar a versão portátil
- **Instalador:** `XerifeDock-Instalador.exe`.
  - Instala só para o seu usuário, sem pedir administrador.
  - Durante a instalação você escolhe: **Iniciar com o Windows**, atalho na Área de Trabalho e abrir ao terminar.
  - Para desinstalar: Configurações do Windows › Aplicativos instalados.
- **Portátil:** `XerifeDock-Portatil.zip`.
  - Descompacte em qualquer pasta ou pendrive e abra o `XerifeDock.exe`.
  - As configurações ficam na pasta `dados`, ao lado do programa.
  - Na primeira vez, a tela de **boas-vindas** pergunta se deve **iniciar com o Windows**. A opção também fica em Configurações › Sistema.

Na primeira execução aparece a tela de **boas-vindas** com as escolhas principais: iniciar com o Windows, ocultar a barra de tarefas, barra superior, posição do Dock e tema.

## Funciona em qualquer monitor
A **escala automática** deixa tudo com o mesmo tamanho visual em qualquer resolução: 1366×768, 1080p, 1440p, 4K, 5K, 8K, telas 16:9, 16:10, 21:9 e 32:9, e qualquer escala do Windows (100–300%). Os monitores mais largos ganham espaço, mas os ícones não ficam miúdos.

| Monitor | Tamanho do ícone na tela |
|---|---|
| 1920×1080 | 56 px (5,2% da altura) |
| 2560×1440 · 3440×1440 · 5120×1440 | 75 px (5,2%) |
| 3840×2160 (4K) | 112 px (5,2%) |
| 7680×4320 (8K) | 225 px (5,2%) |

Os **ajustes manuais** ficam em Configurações › Tamanho e escala:
- escala geral (50–250%);
- tamanho dos ícones;
- espaçamento;
- altura (espessura) do fundo;
- largura máxima do Dock;
- distância da borda;
- arredondamento;
- opacidade.

Há também ajustes para a altura e o texto da barra superior, e para o tamanho dos ícones, a largura e a altura do Launchpad.

## Dock
- **Clique:** abre o app. Se ele já estiver aberto, a janela vem para a frente. Se ela já estiver na frente, é minimizada com a animação **gênio**.
- **Clicar e segurar:** prévia ao vivo das janelas do app.
- **Botão do meio:** nova janela.
- **Botão direito:** opções do app.
- **Arrastar:**
  - para os lados, reorganiza os ícones;
  - para fora do dock, remove o ícone;
  - soltar um app fixa esse item;
  - soltar uma **pasta** cria uma pilha (a de Downloads vem por padrão);
  - soltar um **arquivo em cima de um app** abre o arquivo com ele;
  - soltar em cima da **Lixeira** manda para a Lixeira; em cima de uma pilha, copia para a pasta.
- **Apps recentes:** os últimos três apps fechados (não fixados) ficam ao lado dos abertos.
- **Vários monitores:** encoste o mouse na borda da outra tela e segure um instante: o Dock passa para ela.
- **Ampliação:** igual ao macOS (o ícone fica sob o cursor). Os ícones pulam ao abrir, e uma **bolinha vermelha** aparece quando um app pede atenção.
- **Ocultar automático:** o dock some quando uma janela cobre a área dele.
- **Posição:** embaixo, à esquerda ou à direita, em qualquer monitor.
- **Tela cheia:** em jogos e vídeos, o dock e a barra se escondem.

## Atalhos
| Atalho | Ação |
|---|---|
| Alt+Espaço | Spotlight (apps, arquivos, contas, conversões, ações rápidas e Web) |
| Alt+V | Histórico da área de transferência (escolher um item cola no app) |
| Alt+F1 | Launchpad |
| Alt+F3 | Mission Control (todas as janelas, ao vivo) |
| Espaço no Explorador | Quick Look (imagem, texto ou detalhes do arquivo) |
| Ctrl+Q (opcional) | Encerra o app da frente, como Cmd+Q |

Os quatro primeiros atalhos podem ser **trocados** em Configurações › Atalhos e cantos.

**Ações rápidas do Spotlight:** digite, por exemplo, "modo escuro", "bloquear", "suspender", "reiniciar", "desligar", "esvaziar lixeira", "captura" ou "silenciar".

**Histórico da área de transferência:** guarda os últimos 30 textos copiados só na memória. Nada é gravado em disco, e o que os gerenciadores de senha marcam como sigiloso é ignorado.

**Cantos ativos:** cada canto da tela pode abrir Launchpad, Mission Control, Spotlight, a Central de Notificações, mostrar a Área de Trabalho ou bloquear a tela.

## Barra superior
- **Fundo:** transparente (padrão, reage às janelas e ao papel de parede), vidro ou sólido.
- **Uma barra por monitor** (dá para deixar só no principal).
- **Tocando agora (♪):** aparece quando algum app está tocando, com capa, título, pausar e pular faixa.
- **Logo:** sistema (Sobre, Configurações, Forçar Encerrar, Suspender, Reiniciar, Desligar e Bloquear).
- **Nome do app ativo**, mais Arquivo, Editar, Visualizar, Janela e Ajuda (enviam os atalhos certos para o app).
- **Janela:** Preencher, Centralizar, Metades e Quartos da tela, e Mission Control.
- **⌃ Bandeja:** mostra os ícones da bandeja do Windows (OneDrive, Discord, antivírus…) mesmo com a barra de tarefas oculta.
- **Wi-Fi, bateria (com gráfico) e som.** A **Central de Controle** tem lista de redes Wi-Fi, Modo Escuro, Luz Noturna, brilho e volume.
- **Relógio:** abre a **Central de Notificações**, com a data, o calendário do mês e atalhos para as notificações e os widgets do Windows.

## Launchpad
- Painel com vidro, todos os apps e páginas que deslizam.
- **Busca:** é só começar a digitar.
- **Reorganizar:** clique e segure um ícone e arraste. Leve até a borda para trocar de página.
- **Pastas:** solte um app em cima de outro para criar uma pasta, ou em cima de uma pasta para colocar nela. Botão direito na pasta: renomear ou desfazer. A pasta **Outros** é automática para os utilitários do Windows.
- **Desinstalar:** botão direito no app. Apps da Microsoft Store são removidos na hora (com confirmação); os demais abrem a tela de aplicativos do Windows.

## Área de Trabalho
- **Widgets:** relógio analógico, calendário do mês, sistema (processador, memória e bateria ou disco) e clima. Arraste para mudar de lugar; botão direito para remover.
  - O clima usa o serviço gratuito Open-Meteo. Só o nome da cidade que você digitar é enviado.
- **Stage Manager** (opcional): as janelas que não estão em uso ficam em miniaturas ao vivo na lateral. Clicar numa delas traz essa janela e guarda a que estava aberta.
- **Mesas:** no Mission Control, as áreas de trabalho virtuais do Windows aparecem no topo. Clique para trocar, "+" para criar e botão direito para fechar a atual.

## Aparência
- **Tema:** automático, claro ou escuro.
- **Estilo do vidro:** líquido (mais transparente, com brilho nas bordas) ou clássico.
- **Cor de destaque:** azul, roxo, rosa, vermelho, laranja, amarelo, verde ou grafite.
- **Efeitos sonoros** (opcional): ao esvaziar a Lixeira, mandar um arquivo para ela, fixar e tirar um app do Dock.
- **Ícones desenhados no estilo Mac:**
  - apps do sistema: Arquivos, Ajustes, Calculadora, Notas, Terminal, Loja, Fotos, Câmera, Mail, Paint, Música, Gravador, Mapas, Clima, Captura e Gerenciador de Tarefas;
  - **Calendário** mostra o dia e **Relógio** mostra a hora;
  - **Lixeira** cheia ou vazia.
- **Ícones próprios:** PNG com o nome do app em `icones\` (dentro da pasta de dados).
- **Estilo dos ícones:** Padrão, Escuro, Transparente ou Tingido (cor de destaque), no Dock, no Launchpad, no Spotlight e nos avisos.
- **Pastas do Dock:** botão direito numa pilha › Cor da pasta (8 cores) e Adicionar símbolo (emoji ou letras).
- **Pastas do Windows:** Configurações › Aparência › "Ícones estilo Mac nas pastas do Windows". "Em todas as pastas" pede permissão de administrador.
- **Papéis de parede:** pack com 22 temas originais no estilo do macOS:
  - **estilo macOS recente**, com profundidade, brilho e bordas de seda: Seda Azul, Vinhedo, Florescer, Fluxo, Bolhas, Lago de Vidro, Brilho, Anéis, Pôr do Sol e Néon;
  - **clássicos:** Colinas, Pétalas, Ondas, Costa, Dunas, Ilha, Aurora, Cores, Esferas, Horizonte, Seda e Grafite.
  - Cada tema tem **versão clara e escura**, que pode seguir o tema do Windows sozinha.
  - Os 44 papéis em 4K **já vêm dentro do instalador e da versão portátil**, na pasta `Papeis de Parede`.
  - "Voltar ao meu papel de parede" devolve o papel que você usava antes.
- **Cursor preto estilo Mac** (opcional): seta preta com contorno branco, mão, texto, carregando e redimensionar. Nítido em qualquer resolução, e ao desligar volta o cursor de antes.
- **Modo leve:** para PCs mais simples (sem vidro e sem animação de janela).
- **Windows 10:** os painéis usam fundo sólido no lugar do vidro do Windows 11.

## Notificações e Foco
- **Banners:** aparecem no canto superior direito. Clique para abrir; arraste para a direita ou use o ✕ para dispensar.
- **Central de Notificações:** clique no relógio. Os avisos ficam agrupados por app; clique na pilha para ver todos. "Limpar tudo" apaga também da Central do Windows.
- **Avisos dos outros apps:** lidos da Central de Notificações do Windows. O Windows continua mostrando o banner dele; para ver só o do Dock, desligue os banners do Windows (Configurações › Notificações › Notificações do Windows).
- **Foco:** pela Central de Controle, pela lua na barra ou digitando "np" no Spotlight. Com Foco, os avisos vão direto para a Central, sem banner.
- **Avisos do próprio Dock:** temporizador, download concluído e bateria fraca.

## Janelas
- **Encaixar ao arrastar:** leve a janela até a borda esquerda/direita (metade), a um canto (quarto) ou ao topo (preencher). Uma prévia mostra onde ela vai ficar.
- **Teclado:** Ctrl+Alt+← e → (metades), ↑ (preencher), ↓ (centralizar).
- Enquanto o encaixe do Dock estiver ligado, o "encaixar ao arrastar" do Windows fica desligado; volta ao sair.

## Área de Trabalho
- **Menu do botão direito estilo Finder** no espaço vazio: Nova Pasta, Novo Documento de Texto, Colar, Papel de Parede, Widgets, Visualizar (ocultar ícones, atualizar, personalizar), Terminal. **Shift + botão direito** ou "Mais opções do Windows" abrem o menu original.
- **Protetor de tela:** papel de parede desfocado com data e relógio grandes, depois de X minutos parado (não liga com vídeo ou música tocando). Também pelo canto ativo, pela Central de Controle ou "pt" no Spotlight.

## Segurança
- A barra de tarefas pode ficar **travada oculta**.
- Um **vigia** devolve a barra de tarefas e a animação de minimizar do Windows se o dock fechar de repente.
- **Exportar/Importar configurações** (Configurações › Sistema), para levar tudo para outro PC.
- **Perfis:** salve conjuntos de ajustes com nome (ex.: "Trabalho" e "Jogos") e troque entre eles.
- **Memória:** depois de abrir, e de tempos em tempos quando parado, o Dock devolve ao Windows a memória que não está usando.
- **Atualizações:** ao configurar um link (texto `versão|link`), o dock avisa quando há versão nova.

## Comandos
`--sair` · `--launchpad` · `--spotlight` · `--mission` · `--notificacoes` · `--bandeja` · `--area-transferencia` · `--central` · `--protetor` · `--icones-usuario on|off` · `--config` · `--desinstalar`

## Compilar
Rode `compilar.bat`. Ele usa o compilador do próprio Windows (.NET Framework 4.8) e gera em `bin\`:
- `XerifeDock.exe`;
- `XerifeDock-Instalador.exe`;
- `XerifeDock-Portatil.zip`;

`compilar-net8.bat` gera uma versão alternativa em .NET 8, que precisa do SDK.

## Dados
- **Instalado:** `%APPDATA%\XerifeDock\`.
- **Portátil:** pasta `dados\` ao lado do programa.

Licença: veja `LICENCA.txt`. Gratuito; proibida a venda.
