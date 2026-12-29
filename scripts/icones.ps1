# Desenha o ícone do programa. Usado pelo criar-atalho.ps1.

# Grava um .ico com PNG embutido em 256, 48, 32 e 16 px: um quadrado arredondado escuro, comum aos programas Mythos, com o
# desenho por cima. O desenho recebe onde desenhar, o tamanho em pixels, o coral #FF7A59 e o pincel do fundo.
function New-Icone([string]$caminho, [scriptblock]$desenho) {
    Add-Type -AssemblyName System.Drawing
    $tamanhos = 256, 48, 32, 16
    $coral = [System.Drawing.Color]::FromArgb(255, 0xFF, 0x7A, 0x59)
    $fundo = [System.Drawing.Color]::FromArgb(255, 0x17, 0x17, 0x1C)
    $borda = [System.Drawing.Color]::FromArgb(255, 0x47, 0x2C, 0x25)

    $imagens = foreach ($t in $tamanhos) {
        $bmp = New-Object System.Drawing.Bitmap $t, $t
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.Clear([System.Drawing.Color]::Transparent)

        # Quadrado arredondado escuro.
        $r = [single]($t * 0.22)
        $m = [single]($t * 0.02)
        $l = [single]($t - 2 * $m)
        $caminhoFundo = New-Object System.Drawing.Drawing2D.GraphicsPath
        $caminhoFundo.AddArc($m, $m, 2 * $r, 2 * $r, 180, 90)
        $caminhoFundo.AddArc($m + $l - 2 * $r, $m, 2 * $r, 2 * $r, 270, 90)
        $caminhoFundo.AddArc($m + $l - 2 * $r, $m + $l - 2 * $r, 2 * $r, 2 * $r, 0, 90)
        $caminhoFundo.AddArc($m, $m + $l - 2 * $r, 2 * $r, 2 * $r, 90, 90)
        $caminhoFundo.CloseFigure()
        $pincelFundo = New-Object System.Drawing.SolidBrush $fundo
        $g.FillPath($pincelFundo, $caminhoFundo)
        if ($t -ge 32) {
            $canetaBorda = New-Object System.Drawing.Pen $borda, ([single][Math]::Max(1, $t * 0.015))
            $g.DrawPath($canetaBorda, $caminhoFundo)
            $canetaBorda.Dispose()
        }

        & $desenho $g $t $coral $pincelFundo

        $pincelFundo.Dispose(); $caminhoFundo.Dispose(); $g.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        , $ms.ToArray()
    }

    $saida = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $saida
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$tamanhos.Count)
    $deslocamento = 6 + 16 * $tamanhos.Count
    for ($i = 0; $i -lt $tamanhos.Count; $i++) {
        $t = $tamanhos[$i]; $dados = $imagens[$i]
        $w.Write([byte]($t % 256)); $w.Write([byte]($t % 256))
        $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$dados.Length); $w.Write([uint32]$deslocamento)
        $deslocamento += $dados.Length
    }
    foreach ($dados in $imagens) { $w.Write($dados) }
    $w.Flush()
    [IO.File]::WriteAllBytes($caminho, $saida.ToArray())
    $w.Dispose()
}

# Proteu, que troca de rosto: uma máscara.
function New-IconeProteu([string]$caminho) {
    New-Icone $caminho {
        param($g, $t, $coral, $pincelFundo)

        $c = [single]($t / 2)
        $mascara = New-Object System.Drawing.Drawing2D.GraphicsPath
        $mascara.AddBezier([single]($t * 0.2), [single]($t * 0.27), [single]($t * 0.38), [single]($t * 0.2), [single]($t * 0.62), [single]($t * 0.2), [single]($t * 0.8), [single]($t * 0.27))
        $mascara.AddBezier([single]($t * 0.8), [single]($t * 0.27), [single]($t * 0.84), [single]($t * 0.6), [single]($t * 0.66), [single]($t * 0.82), $c, [single]($t * 0.82))
        $mascara.AddBezier($c, [single]($t * 0.82), [single]($t * 0.34), [single]($t * 0.82), [single]($t * 0.16), [single]($t * 0.6), [single]($t * 0.2), [single]($t * 0.27))
        $mascara.CloseFigure()
        $pincel = New-Object System.Drawing.SolidBrush $coral
        $g.FillPath($pincel, $mascara)

        # Olhos e boca.
        foreach ($lado in -1, 1) {
            $g.FillEllipse($pincelFundo, [single]($c + $lado * $t * 0.14 - $t * 0.07), [single]($t * 0.38), [single]($t * 0.14), [single]($t * 0.1))
        }
        $g.FillPie($pincelFundo, [single]($t * 0.36), [single]($t * 0.46), [single]($t * 0.28), [single]($t * 0.24), 0, 180)
        $pincel.Dispose(); $mascara.Dispose()
    }
}
