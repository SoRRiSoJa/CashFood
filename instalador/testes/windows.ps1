# Instalação no Windows de verdade, com o Docker simulado: acentos, atalhos, comando no PATH e portas. Roda no GitHub, no PowerShell 5.1.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path (Split-Path $PSScriptRoot)
$t = Join-Path $env:RUNNER_TEMP 'Instalação de teste'
New-Item -ItemType Directory -Force "$t\bin", "$t\site", "$t\p\CashFood-x" | Out-Null
$env:DOCKER_FALSO_LOG = "$t\docker.log"
Set-Content "$t\bin\docker.cmd" "@python `"$raiz\instalador\testes\docker_falso.py`" %*" -Encoding Ascii
$env:PATH = "$t\bin;$env:PATH"
Set-Content "$t\site\Entrar" 'ok'
$site = Start-Process python -ArgumentList '-m', 'http.server', '5390', '--bind', '127.0.0.1', '--directory', "`"$t\site`"" -PassThru -WindowStyle Hidden
function Conferir($nome, $certo) { if ($certo) { Write-Host "ok  $nome" } else { throw "FALHOU  $nome" } }
try {
    Copy-Item "$raiz\instalar.ps1", "$raiz\instalador", "$raiz\docker-compose.yml" "$t\p\CashFood-x" -Recurse
    Compress-Archive "$t\p\CashFood-x" "$t\pacote.zip"
    $env:CASHFOOD_PACOTE = "$t\pacote.zip"; $env:CASHFOOD_SEM_NAVEGADOR = '1'
    # Como o usuário faz: o texto baixado, sem arquivo.
    $texto = [IO.File]::ReadAllText("$raiz\instalar.ps1")
    $pasta = "$t\Cantina São João"
    # A 5390 já tem o site falso: a instalação deve recusar, e depois ela é escrita à mão para a espera da tela funcionar.
    & ([scriptblock]::Create($texto)) -Pasta $pasta -Porta 5390
    Conferir 'recusa porta ocupada' ($LASTEXITCODE -eq 1)
    Remove-Item $pasta -Recurse -Force
    New-Item -ItemType Directory $pasta | Out-Null
    [IO.File]::WriteAllText("$pasta\.env", "COMPOSE_PROJECT_NAME=cashfood`nWEB_PORTA=5390`nADMIN_SENHA=x`n")
    $env:DOCKER_FALSO_VOLUME = '1'
    & ([scriptblock]::Create($texto)) -Pasta $pasta
    Conferir 'instala' ($LASTEXITCODE -eq 0)
    $linhas = [IO.File]::ReadAllText("$pasta\.env")
    Conferir '.env sem BOM e com a pasta acentuada' ([IO.File]::ReadAllBytes("$pasta\.env")[0] -ne 0xEF -and $linhas.Contains('CASHFOOD_ATALHO='))
    Conferir 'cópia antes de atualizar' (@(Get-ChildItem "$pasta\backups" -Filter 'cashfood-antes-de-atualizar-*.dump').Count -eq 1)
    foreach ($lugar in 'Desktop', 'Programs') {
        $lnk = Join-Path ([Environment]::GetFolderPath($lugar)) 'CashFood.lnk'
        Conferir "atalho em $lugar" (Test-Path $lnk)
        $a = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
        Conferir "ícone e pasta do atalho em $lugar" ($a.Arguments.Contains($pasta) -and (Test-Path $a.IconLocation.Split(',')[0]))
    }
    # O mesmo que o clique no ícone faz.
    $p = Start-Process $a.TargetPath -ArgumentList $a.Arguments -Wait -PassThru -WindowStyle Hidden
    Conferir 'o ícone abre o sistema' ($p.ExitCode -eq 0)
    Conferir 'cópia do dia' (Test-Path "$pasta\backups\cashfood-$(Get-Date -Format 'yyyy-MM-dd').dump")
    $cmd = Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\cashfood.cmd'
    if (Test-Path $cmd) {
        $saida = & $cmd situacao | Out-String
        Conferir 'comando cashfood, com acentos' ($LASTEXITCODE -eq 0 -and $saida -match 'Endere.o: http://localhost:5390')
    }
    & powershell -NoProfile -ExecutionPolicy Bypass -File "$pasta\app\instalador\cashfood.ps1" desinstalar
    Conferir 'desinstala' ($LASTEXITCODE -eq 0 -and -not (Test-Path $lnk) -and -not (Test-Path $cmd) -and (Test-Path "$pasta\.env"))
    Write-Host 'Tudo certo (Windows).'
}
finally { Stop-Process $site -ErrorAction SilentlyContinue }
exit 0
