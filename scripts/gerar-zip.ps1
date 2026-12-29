# Gera o zip do Mythos Proteu para quem só vai usar o programa: dist\Mythos-Proteu-<versão>-win-x64.zip.
# 1. dotnet publish do Mythos.Proteu.App em Release, num executável só.
# 2. Junta o LEIA-ME.txt (de scripts\LEIA-ME.txt, com a versão preenchida).
# 3. Compacta tudo dentro da pasta "Mythos Proteu" e mostra o caminho, o tamanho, o SHA256 e a versão com o commit.
# Tudo é montado numa pasta temporária própria, apagada no fim. A pasta publish (do atalho) não é usada, então o Proteu pode
# ficar aberto. O zip só vai para dist quando está completo; o da mesma versão é substituído.
#
# O .NET 11 não vai junto: o Windows carrega a câmera fora do programa, e ela só acha o .NET instalado no computador.

$ErrorActionPreference = 'Stop'

$pasta      = $PSScriptRoot
$raiz       = Split-Path $pasta -Parent
$projeto    = Join-Path $raiz 'Mythos.Proteu.App\Mythos.Proteu.App.csproj'
$leiaMe     = Join-Path $pasta 'LEIA-ME.txt'
$dist       = Join-Path $raiz 'dist'
$temporaria = Join-Path ([IO.Path]::GetTempPath()) "mythos-proteu-zip-$([Guid]::NewGuid().ToString('N'))"
$conteudo   = Join-Path $temporaria 'Mythos Proteu'
$codigo     = 0

# Compacta a pasta com "/" nos nomes: o Compress-Archive do PowerShell 5.1 grava "\", que alguns programas não entendem.
function New-Zip([string]$origem, [string]$destino) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $base = Split-Path $origem -Parent
    $zip = [IO.Compression.ZipFile]::Open($destino, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($arquivo in Get-ChildItem -LiteralPath $origem -Recurse -File -Force) {
            $nome = $arquivo.FullName.Substring($base.Length).TrimStart('\').Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $arquivo.FullName, $nome,
                [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally {
        $zip.Dispose()
    }
}

try {
    New-Item -ItemType Directory -Path $temporaria | Out-Null

    $versao = "$(& dotnet msbuild $projeto -getProperty:Version)".Trim()
    if ($LASTEXITCODE -ne 0 -or $versao -notmatch '^\d+\.\d+\.\d+[\w.-]*$') {
        throw "Não foi possível ler a versão do projeto: $versao"
    }

    # O executável guarda "<versão>+<commit>" (ProductVersion); com mudanças sem commit, esse commit não descreve o zip.
    $semCommit = $true
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $mudancas = @(& git -C $raiz status --porcelain)
        $semCommit = $LASTEXITCODE -ne 0 -or $mudancas.Count -gt 0
    }

    # 1. Publicação. Os arquivos intermediários também ficam na pasta temporária (--artifacts-path), sem mexer em bin e obj.
    # DebugType=none: sem .pdb e sem os caminhos deste computador dentro das dlls.
    Write-Host "Publicando o Mythos Proteu $versao..."
    & dotnet publish $projeto -c Release -r win-x64 --self-contained false -o $conteudo `
        --artifacts-path (Join-Path $temporaria 'artifacts') `
        -p:PublishSingleFile=true -p:DebugType=none -p:SatelliteResourceLanguages=pt-BR --nologo
    if ($LASTEXITCODE -ne 0) {
        $codigo = $LASTEXITCODE
        throw "O dotnet publish falhou (código $codigo)."
    }

    # Os símbolos de pacotes de terceiros, se houver, também não vão.
    Get-ChildItem -LiteralPath $conteudo -Recurse -File -Filter '*.pdb' | Remove-Item

    $produto = (Get-Item -LiteralPath (Join-Path $conteudo 'Mythos.Proteu.exe')).VersionInfo.ProductVersion

    # 2. LEIA-ME em UTF-8 com BOM e CRLF, para abrir certo em qualquer Bloco de Notas.
    $texto = [IO.File]::ReadAllText($leiaMe).Replace('{versao}', $versao).Replace("`r`n", "`n").Replace("`n", "`r`n")
    [IO.File]::WriteAllText((Join-Path $conteudo 'LEIA-ME.txt'), $texto, (New-Object System.Text.UTF8Encoding $true))

    # 3. Zip: completo na pasta temporária e só então em dist.
    Write-Host 'Compactando...'
    $nomeZip = "Mythos-Proteu-$versao-win-x64.zip"
    $zipTemporario = Join-Path $temporaria $nomeZip
    New-Zip $conteudo $zipTemporario
    $quantidade = @(Get-ChildItem -LiteralPath $conteudo -Recurse -File -Force).Count
    $hash = (Get-FileHash -LiteralPath $zipTemporario -Algorithm SHA256).Hash

    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    $destino = Join-Path $dist $nomeZip
    Move-Item -LiteralPath $zipTemporario -Destination $destino -Force

    Write-Host ''
    Write-Host "Zip:     $destino"
    Write-Host ("Tamanho: {0:N1} MB ({1} arquivos)" -f ((Get-Item -LiteralPath $destino).Length / 1MB), $quantidade)
    Write-Host "SHA256:  $hash"
    Write-Host "Versão:  $produto"
    if ($semCommit) {
        Write-Host 'Atenção: há mudanças sem commit no repositório. Este zip não corresponde a um commit.' -ForegroundColor Yellow
    }
}
catch {
    if ($codigo -eq 0) { $codigo = 1 }
    Write-Host "$($_.Exception.Message) O zip não foi gerado." -ForegroundColor Red
}
finally {
    # Só a pasta criada por esta execução.
    if (Test-Path -LiteralPath $temporaria) {
        Remove-Item -LiteralPath $temporaria -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit $codigo
