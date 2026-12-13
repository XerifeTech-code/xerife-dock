# Plano: Xerife Dock com cara de macOS completo (1.4 → 1.6)

O que **já existe** e não entra aqui: Central de Controle, Spotlight + Perguntar, Launchpad, Mission Control, Mesas,
Stage Manager, Pilhas, widgets na mesa, notificações estilo Mac + Foco + Atividades ao Vivo, protetor de tela,
Visualização Rápida, histórico da área de transferência, encaixe de janelas, cantos ativos, cursores e ícones estilo Mac,
24 temas de papel de parede (claro/escuro) com a ponte por horário, gênio novo (1.3).

Legenda: ✅ feito · 🔧 em andamento · ⏳ na fila · ⚠️ limitado pelo Windows · ❌ impossível

## Lote 1 · Ajustes do Sistema (1.4)
- ✅ A janela de configurações vira **"Ajustes do Sistema"**: busca no topo, cartão da conta (foto e nome do usuário do Windows),
  barra lateral com **ícones coloridos em quadradinhos** agrupados como no Mac.
- ✅ Páginas novas com controles reais:
  - **Wi-Fi** (lista de redes, conectar, liga/desliga), **Bluetooth**, **Rede** (IP, VPN → Windows).
  - **Som** (volume, saída, efeitos de alerta), **Telas** (brilho, luz noturna, escala → Windows).
  - **Bateria/Energia** (nível, modo de energia, economia).
  - **Geral** (Sobre este PC com especificações estilo "Sobre este Mac", Armazenamento com barra colorida,
    Itens de Início, Data e Hora, Idioma).
  - **Privacidade e Segurança**, **Usuários**, **Teclado**, **Mouse/Trackpad**, **Impressoras** (atalhos para o Windows).
- ✅ Menu do logo: "Sobre este PC" abre a janela própria estilo Mac; "Ajustes do Sistema…" abre a nova janela.

## Lote 2 · Barra de menus e notificações (1.4)
- ✅ Menus **reais** do app da frente (menus Win32; nos apps sem menu clássico ficam os genéricos de hoje).
- ✅ Ícones da bandeja do Windows na barra (já existia: botão ⌃).
- ✅ Central de Notificações **com widgets** embaixo do calendário (clima, bateria, lembretes do dia).
- ✅ Notificações agrupadas por app, com "Limpar tudo" (já existia).

## Lote 3 · Atalhos ⌘ e gestos (1.5)
- ✅ Modo "Alt = ⌘" (opcional, em Atalhos e cantos): ⌘Q, ⌘W, ⌘H (ocultar), ⌘M (minimizar), ⌘, (ajustes do app), ⌘Espaço (Spotlight).
- ✅ **⌘Tab** com seletor de apps estilo Mac (ícones grandes em vidro).
- ✅ **Capturas ⌘⇧3 / ⌘⇧4 / ⌘⇧5** com a miniatura flutuante no canto (arrastar, editar, apagar).
- 🔧 Gestos no touchpad de precisão: 3 dedos ↑ Mission Control, ↓ App Exposé, ← → troca de Mesa (Raw Input; falta testar com os dedos). ⚠️ os do Windows precisam ficar em "Nada".

## Lote 4 · Apps do sistema (1.5)
- ✅ **Monitor de Atividade** (CPU, Memória, Disco, Rede; encerrar processo).
- ✅ **Itens Recentes** no menu do logo (apps e documentos).
- ✅ **Compartilhar** (Compartilhamento por Proximidade do Windows) na miniatura das capturas, nos arquivos das Pilhas e no menu da Pilha no Dock.
- ✅ **Finder** leve (Favoritos, Locais, Etiquetas, Ícones/Lista/Colunas/Galeria, busca, Visualização Rápida): barra lateral de favoritos, etiquetas coloridas, visualização em colunas e galeria.

## Lote 5 · Aparência, papéis e animações (1.6)
- Papéis de parede:
  - ✅ **8 Minimalistas** novos (Degradê Suave, Dunas Mínimas, Esfera, Curvas de Nível, Horizonte Calmo, Vidro Fosco, Arcos, Tom Único).
  - ✅ **10 Vívidos** novos (Vidro Líquido, Ondas 3D, Neon Suave, Gotas de Cor, Morros em Camadas, Formas Flutuantes, Gradiente de Malha, Papel Dobrado, Pôr do Sol em Faixas, Escuro OLED) e brilho/granulação melhores nos 12 originais.
  - 🔧 **6 Paisagens** por IA local (geradas no PC, ampliadas para 4K) — aguardando as fotos em `assets/paisagens`.
  - ✅ **Dinâmicos** para todos os temas: "Dinâmico (segue o sol)" passa do claro ao escuro aos poucos no nascer e no pôr do sol.
  - ✅ **Protetor em movimento**: 3 vídeos calmos (Aurora, Lava Suave, Oceano) ou um MP4 seu; ao voltar, o quadro vira o papel de parede. ⚠️ Vídeo atrás dos ícones: o Windows 11 recente não mostra (fica só em teste, `XDOCK_VIDEO_MESA=1`).
  - ✅ "Embaralhar" a cada hora/dia. ✅ Papel por Mesa e por monitor. ✅ Fotos da pasta do usuário (trocam a cada hora/dia). ✅ Cor de destaque acompanha o papel.
  - ✅ **8 Coloridos** novos (Ondas de Cor, Pétalas, Fitas, Aurora, Bolhas, Prisma, Montanhas Coloridas, Redemoinho): clima de Mac, tablet e celular, desenho próprio.
- Aparência:
  - ✅ Tamanho dos ícones da barra lateral do Finder, contraste aumentado, reduzir transparência (segue o Windows), cor de destaque por app.
  - ✅ Fonte Inter 4.1 oficial embutida no .exe (`assets/fonts`, licença em `OFL.txt`). ✅ Sons do sistema no estilo Xerife (próprios, feitos pelo Dock; voltam os seus ao desligar ou desinstalar).
  - ✅ (pelo protetor de tela) Tela de bloqueio estilo Mac (relógio grande sobre o papel; a senha continua a do Windows). ⚠️
  - ⚠️ Semáforo vermelho/amarelo/verde sobre janelas de outros apps (experimental, desligado por padrão).
- Animações:
  - ✅ Ícone "pulando" ao abrir (já existia). ✅ Janela saindo do ícone ao abrir um app pelo Dock.
  - ✅ Mola (spring) no Launchpad, pastas, painéis e seletor de apps.
  - ✅ Troca de Mesa deslizando (a animação do próprio Windows, pelos gestos e pelo Mission Control), agora emendando um deslize no outro sem tranco; "Mostrar Área de Trabalho" afastando as janelas.
  - ✅ Efeito "Sugar" como terceira opção de minimizar.
- Velocidade:
  - ✅ Cache dos papéis (em disco, e as miniaturas na memória). ✅ "Modo leve" já corta vidro e animações.
  - ✅ Ícones novos carregados em segundo plano; com o PC parado, os relógios internos desaceleram.

## Lote 6 · Finder, Pilhas e widgets
- ✅ Finder: abas (Ctrl+T, Ctrl+W, clique do meio), copiar/recortar/colar e arrastar com barra de progresso, renomear no lugar (F2), Nova Pasta, Recentes e Pastas Inteligentes.
- ✅ Pilhas em Leque, Grade ou Lista (automático como no Mac), ordenar por data/nome/tipo, arrastar arquivo para fora.
- ✅ Widgets novos: Relógio Digital, Agenda (com aviso 5 min antes) e Notas.

## Anúncios dos patrocinadores
- ✅ Quadro no canto (só depois de ~5 h de uso, volta de tempos em tempos), faixa nos Ajustes e aviso no Sobre. O Xerife Dock é e continua gratuito e completo; o Pix de R$ 5 só tira os anúncios (Xerife Vendas 1.15.0, licença "Xerife Dock").

## Impossível no Windows
❌ Siri · iCloud · Handoff/Continuidade com iPhone · AirDrop com aparelhos Apple · App Store · trocar o login real do Windows ·
sons, fontes e papéis originais da Apple (direitos autorais: tudo aqui é desenho próprio).

Legenda extra: 🔧 = escrito e compilado, falta testar na tela.

## Antes de distribuir
- 🔧 Gerar de novo o pack 4K (56 temas = 112 papéis) quando as paisagens chegarem; os 3 vídeos já estão na pasta `Papeis de Parede (4K)`.
- 🔧 Enviar o plugin Xerife Vendas 1.15.0 ao site (precisa do "ok").
- ✅ Inter oficial (rsms/inter 4.1, licença OFL) em `assets/fonts` com `OFL.txt`.

## Regras
- Tudo vai primeiro para o teste em `bin\teste` (ao lado da versão instalada). Só distribui com o "pode atualizar".
- Sem crédito do Claude em commits ou no projeto.
