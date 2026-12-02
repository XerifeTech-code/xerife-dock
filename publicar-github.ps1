# Publica o Xerife Dock no GitHub: código + postagem (README) e, na página de Releases,
# o instalador e a versão portátil (cada um tem ~150 MB, acima do limite de 100 MB por arquivo do repositório).
# Uso: rode compilar.bat antes e depois:  .\publicar-github.ps1 -Repo xerife-dock
param([string]$Repo = "xerife-dock", [string]$Versao = "1.2.0")
$ErrorActionPreference = "Continue"   # o gh escreve avisos no stderr; o PowerShell 5.1 trataria como erro
Set-Location $PSScriptRoot

gh auth status | Out-Null
$login = gh api user --jq .login
$id = gh api user --jq .id
"Conta: $login"

if (-not (Test-Path ".git")) { git init -b main | Out-Null }
git config user.name "Xerife Tech"
git config user.email "$id+$login@users.noreply.github.com"   # e-mail privado do GitHub (o seu e-mail não fica público)
git add -A
$msg = @"
Xerife Dock $Versao

Dock, barra superior, Launchpad, Spotlight, Central de Controle, notificações,
widgets e mais no estilo do macOS para Windows 10 e 11. Código completo,
papéis de parede 4K e a postagem com imagens (README).

"@
git diff --cached --quiet
if ($LASTEXITCODE -ne 0) { git commit -q -m $msg }

$existe = gh repo view "$login/$Repo" --json name 2>$null
if (-not $existe) {
    gh repo create "$login/$Repo" --public --source . --remote origin --description "Deixe o Windows 10 e 11 com a cara dos Macs atuais: Dock, barra superior, Launchpad, Spotlight, notificações e widgets. Grátis e em português. Criado por Xerife Tech." --homepage "https://www.youtube.com/@xerifetech"
} elseif (-not (git remote 2>$null | Select-String origin)) {
    git remote add origin "https://github.com/$login/$Repo.git"
}
git push -u origin main

gh repo edit "$login/$Repo" --add-topic windows --add-topic macos --add-topic dock --add-topic wpf --add-topic csharp --add-topic launchpad --add-topic customization --add-topic pt-br

$notas = @"
## Xerife Dock $Versao

**Downloads:**
- **XerifeDock-Instalador.exe:** instala só para o seu usuário, com a opção "iniciar com o Windows".
- **XerifeDock-Portatil.zip:** descompacte e abra o ``XerifeDock.exe``.

Os dois já trazem os 44 papéis de parede em 4K e o .NET Framework 4.8 oficial da Microsoft (usado só em Windows 10 antigos).

**Novidades (macOS Sequoia e Tahoe):**
- Notificações em banner e Central de Notificações com os avisos dos outros apps.
- Modos de Foco.
- Central de Controle e barra superior personalizáveis, com Bluetooth, gravar tela, temporizador e atividades ao vivo.
- Estilos de ícone (Escuro, Transparente e Tingido), pastas coloridas com símbolo e ícones estilo Mac nas pastas do Windows.
- Encaixe de janelas ao arrastar e Launchpad por categoria.
- Spotlight com filtros e códigos curtos.
- Papel de parede por horário, protetor de tela com relógio grande e menu da Área de Trabalho estilo Finder.

Se o Windows mostrar "O Windows protegeu o computador", clique em **Mais informações › Executar assim mesmo** (o programa não tem assinatura digital paga).

Criado por **Xerife Tech** · https://www.youtube.com/@xerifetech
"@
$tag = "v$Versao"
gh release view $tag --repo "$login/$Repo" 2>$null | Out-Null
if ($LASTEXITCODE -eq 0) { gh release upload $tag "bin\XerifeDock-Instalador.exe" "bin\XerifeDock-Portatil.zip" --repo "$login/$Repo" --clobber }
else { gh release create $tag "bin\XerifeDock-Instalador.exe" "bin\XerifeDock-Portatil.zip" --repo "$login/$Repo" --title "Xerife Dock $Versao" --notes $notas --latest }

"PRONTO: https://github.com/$login/$Repo"
"RELEASE: https://github.com/$login/$Repo/releases/tag/$tag"
