# Publica o Mythos Proteu e cria (ou recria) o atalho "Mythos Proteu" na área de trabalho.
# 1. Gera o ícone scripts\proteu.ico, só se ainda não existir (o arquivo é versionado).
# 2. dotnet publish do Mythos.Proteu.App em Release para <repositório>\publish (dependente do .NET 11 instalado).
# 3. Cria o atalho apontando para publish\Mythos.Proteu.exe.
# Não instala o componente da câmera: isso é feito dentro do programa, no botão Instalar.
# Rode de novo depois de mudanças no código, com o Proteu fechado.

$ErrorActionPreference = 'Stop'

$pasta      = $PSScriptRoot
$raiz       = Split-Path $pasta -Parent
$projeto    = Join-Path $raiz 'Mythos.Proteu.App\Mythos.Proteu.App.csproj'
$publicacao = Join-Path $raiz 'publish'
$executavel = Join-Path $publicacao 'Mythos.Proteu.exe'
$icone      = Join-Path $pasta 'proteu.ico'

# 1. Ícone (antes do publish: o csproj o usa no executável).
if (-not (Test-Path $icone)) {
    . (Join-Path $pasta 'icones.ps1')
    New-IconeProteu $icone
    Write-Host "Ícone gerado em $icone"
}

# 2. Publicação. Com o programa publicado aberto, os arquivos estão em uso e o publish falharia no meio.
$abertos = Get-Process -Name 'Mythos.Proteu' -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and ([IO.Path]::GetFullPath($_.Path) -eq [IO.Path]::GetFullPath($executavel)) }
if ($abertos) {
    Write-Host 'O Mythos Proteu publicado está aberto. Feche a janela dele e rode este script de novo.' -ForegroundColor Yellow
    exit 1
}

Write-Host "Publicando o Mythos Proteu em $publicacao..."
& dotnet publish $projeto -c Release -o $publicacao --nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host "O dotnet publish falhou (código $LASTEXITCODE). O atalho não foi alterado." -ForegroundColor Red
    exit $LASTEXITCODE
}

# 3. Atalho.
$desktop = [Environment]::GetFolderPath('Desktop')
$shell = New-Object -ComObject WScript.Shell
$atalho = $shell.CreateShortcut((Join-Path $desktop 'Mythos Proteu.lnk'))
$atalho.TargetPath = $executavel
$atalho.WorkingDirectory = $publicacao
$atalho.IconLocation = "$icone,0"
$atalho.Description = 'Câmera virtual com imagem parada'
$atalho.Save()

Write-Host "Atalho criado em $desktop\Mythos Proteu.lnk"
