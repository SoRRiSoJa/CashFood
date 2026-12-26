# Comando do dia a dia do CashFood no Windows. Criado pelo instalar.ps1.
# Gravado em UTF-8 com BOM: sem ele, o PowerShell 5.1 do Windows troca os acentos.
param([string]$Comando = 'iniciar', [string]$Arquivo, [switch]$Atalho, [switch]$Sim)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$env:DOCKER_CLI_HINTS = 'false'

$Pasta = $env:CASHFOOD_PASTA
if (-not $Pasta) { $Pasta = Split-Path (Split-Path $PSScriptRoot) }
$App = if ($env:CASHFOOD_APP) { $env:CASHFOOD_APP } else { Join-Path $Pasta 'app' }
$ArquivoEnv = Join-Path $Pasta '.env'

function Ler($chave) {
    foreach ($linha in [IO.File]::ReadAllLines($ArquivoEnv)) { if ($linha.StartsWith("$chave=")) { return $linha.Substring($chave.Length + 1) } }
}
function Compor { & docker compose --project-directory $App --env-file $ArquivoEnv @args }
# O PowerShell 5.1 trata como erro qualquer texto que o Docker escreve na saída de erros, até o andamento.
function Calado([scriptblock]$bloco) {
    $ErrorActionPreference = 'Continue'
    $script:Saida = & $bloco 2>&1 | ForEach-Object { "$_" }
    return $LASTEXITCODE -eq 0
}
function Endereco { $d = Ler 'DOMINIO_EQUIPE'; if ($d) { "https://$d" } else { "http://localhost:$(Ler 'WEB_PORTA')" } }

function GarantirDocker {
    if (Calado { docker info }) { return }
    $programa = Join-Path "$env:ProgramFiles" 'Docker\Docker\Docker Desktop.exe'
    if (-not (Test-Path $programa)) { throw 'O Docker Desktop não está instalado.' }
    Write-Host 'Ligando o Docker (pode levar um ou dois minutos)...'
    Start-Process $programa
    for ($n = 0; $n -lt 120; $n++) { Start-Sleep 2; if (Calado { docker info }) { return } }
    throw 'O Docker não respondeu. Abra o Docker Desktop, confira se ele pede alguma confirmação e tente de novo.'
}
function EsperarWeb {
    $ProgressPreference = 'SilentlyContinue'
    for ($n = 0; $n -lt 60; $n++) {
        try { Invoke-WebRequest "http://127.0.0.1:$(Ler 'WEB_PORTA')/Entrar" -UseBasicParsing -TimeoutSec 5 | Out-Null; return } catch { Start-Sleep 1 }
    }
    throw 'O sistema ligou, mas a tela não abriu. Veja: cashfood registros'
}
function Subir {
    if (-not (Calado { Compor up -d --no-build --remove-orphans --wait --wait-timeout 300 })) {
        $script:Saida | Select-Object -Last 15 | Write-Host
        throw 'O sistema não ligou. Seus dados continuam guardados. Veja a causa com: cashfood registros'
    }
}

function PastaBackups { $p = Ler 'CASHFOOD_BACKUPS'; if ($p) { $p } else { Join-Path $Pasta 'backups' } }
function CopiarBanco([string]$nome) {
    $pastaCopias = PastaBackups
    New-Item -ItemType Directory -Force $pastaCopias | Out-Null
    $destino = Join-Path $pastaCopias "$nome.dump"
    # O arquivo é feito dentro do container e copiado: o redirecionamento do PowerShell estraga dados binários.
    try {
        $certo = (Calado { Compor exec -T db pg_dump -U cashfood -Fc -f /tmp/copia.dump cashfood }) -and (Calado { Compor exec -T db pg_restore -l /tmp/copia.dump }) -and
            (Calado { Compor cp db:/tmp/copia.dump "$destino.parcial" })
    }
    finally { Calado { Compor exec -T db rm -f /tmp/copia.dump } | Out-Null }
    if (-not $certo) { Remove-Item "$destino.parcial" -ErrorAction SilentlyContinue; throw "A cópia do banco não foi feita. Confira se o sistema está ligado, o espaço em disco e a pasta $pastaCopias" }
    Move-Item -Force "$destino.parcial" $destino
    # Ficam as 10 mais novas. São dados pessoais: guardar para sempre não é opção.
    Get-ChildItem $pastaCopias -Filter 'cashfood-*.dump' | Sort-Object LastWriteTime -Descending | Select-Object -Skip 10 | Remove-Item
    return $destino
}

function Iniciar {
    GarantirDocker
    Write-Host 'Abrindo o CashFood...'
    Subir
    EsperarWeb
    Write-Host "CashFood no ar em $(Endereco)"
    if ((Ler 'CASHFOOD_MODO') -eq 'desktop' -and $env:CASHFOOD_SEM_NAVEGADOR -ne '1') { Start-Process (Endereco) }
    $hoje = "cashfood-$(Get-Date -Format 'yyyy-MM-dd')"
    if (-not (Test-Path (Join-Path (PastaBackups) "$hoje.dump"))) {
        Write-Host 'Guardando a cópia de segurança de hoje...'
        CopiarBanco $hoje | Out-Null
    }
}

function Restaurar {
    if (-not $Arquivo -or -not (Test-Path $Arquivo -PathType Leaf)) { throw "Informe o arquivo. As cópias ficam em $(PastaBackups)" }
    if (-not $Sim -and (Read-Host "O banco atual será trocado pelo conteúdo de $Arquivo. Digite RESTAURAR para continuar") -cne 'RESTAURAR') { throw 'Nada foi alterado.' }
    GarantirDocker
    if (-not (Calado { Compor up -d --no-build --wait db })) { throw 'O banco não ligou.' }
    # Restaura ao lado e troca no fim: se algo der errado, o banco atual nem foi tocado.
    try {
        if (-not ((Calado { Compor cp $Arquivo db:/tmp/volta.dump }) -and (Calado { Compor exec -T -u root db chmod 644 /tmp/volta.dump }) -and (Calado { Compor exec -T db pg_restore -l /tmp/volta.dump }))) { throw 'O arquivo não é uma cópia válida. Nada foi alterado.' }
        $antes = CopiarBanco "cashfood-antes-de-restaurar-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
        Calado { Compor exec -T db dropdb -U cashfood --if-exists cashfood_restaurado } | Out-Null
        if (-not ((Calado { Compor exec -T db createdb -U cashfood cashfood_restaurado }) -and (Calado { Compor exec -T db pg_restore -U cashfood -d cashfood_restaurado --single-transaction /tmp/volta.dump }))) {
            Calado { Compor exec -T db dropdb -U cashfood --if-exists cashfood_restaurado } | Out-Null
            throw 'A restauração falhou. O banco atual não foi alterado.'
        }
    }
    finally { Calado { Compor exec -T -u root db rm -f /tmp/volta.dump } | Out-Null }
    Calado { Compor stop api web } | Out-Null
    if (-not ((Calado { Compor exec -T db dropdb -U cashfood --force cashfood }) -and (Calado { Compor exec -T db psql -q -U cashfood -d postgres -c 'alter database cashfood_restaurado rename to cashfood' }))) { throw "A troca do banco falhou. O banco anterior está em $antes" }
    Subir
    Write-Host "Pronto. O banco anterior foi guardado em $antes"
    Write-Host 'Dados pessoais eliminados depois daquela cópia voltaram: repita as eliminações.'
}

function Desinstalar {
    GarantirDocker
    Compor down
    if ($LASTEXITCODE -ne 0) { throw 'Não consegui parar o sistema.' }
    foreach ($item in (Ler 'CASHFOOD_ATALHO'), (Ler 'CASHFOOD_ATALHO2')) { if ($item -like '*.lnk') { Remove-Item $item -ErrorAction SilentlyContinue } }
    Write-Host "O programa foi removido. Seus dados continuam guardados:"
    Write-Host "  banco      volume $(Ler 'COMPOSE_PROJECT_NAME')_dados do Docker"
    Write-Host "  senhas     $ArquivoEnv"
    Write-Host "  cópias     $(PastaBackups)"
    Write-Host 'Desinstalar o Docker Desktop apaga o banco: guarde uma cópia antes. Para voltar a usar, rode o instalador de novo.'
    # Por último: é o arquivo que está executando este comando.
    $cmd = Ler 'CASHFOOD_COMANDO'
    if ($cmd -like '*.cmd') { Remove-Item $cmd -ErrorAction SilentlyContinue }
}

function Ajuda {
    Write-Host @'
Uso: cashfood [comando]

  iniciar              liga o sistema e abre o navegador (é o padrão)
  parar                desliga, mantendo os dados
  situacao             mostra o que está no ar e o endereço
  atualizar            baixa e instala a versão mais nova, com backup antes
  backup               guarda uma cópia do banco agora
  restaurar ARQUIVO    volta o banco para uma cópia
  registros            mostra as mensagens do sistema, para investigar erros
  desinstalar          remove o programa, mantendo os dados
'@
}

try {
    if (-not (Test-Path $ArquivoEnv)) { throw "Instalação incompleta: falta $ArquivoEnv" }
    switch ($Comando) {
        'iniciar' { Iniciar }
        'parar' { GarantirDocker; if (-not (Calado { Compor stop })) { throw 'Não consegui desligar.' }; Write-Host 'CashFood desligado. Seus dados estão guardados.' }
        'situacao' { GarantirDocker; Compor ps --format "table {{.Service}}`t{{.Status}}"; Write-Host "Endereço: $(Endereco)" }
        'atualizar' {
            $instalador = [scriptblock]::Create([IO.File]::ReadAllText((Join-Path $App 'instalar.ps1')))
            & $instalador -Pasta $Pasta
            if ($LASTEXITCODE -ne 0) { exit 1 }
        }
        'backup' { GarantirDocker; Write-Host "Cópia guardada em $(CopiarBanco "cashfood-$(Get-Date -Format 'yyyy-MM-dd-HHmmss')")" }
        'restaurar' { Restaurar }
        'registros' { GarantirDocker; Compor logs --tail 200 api web db }
        'desinstalar' { Desinstalar }
        # Usados pelo instalador.
        '_docker' { GarantirDocker }
        '_montar' { Compor build --pull; if ($LASTEXITCODE -ne 0) { throw 'A montagem falhou.' } }
        '_subir' { Subir; EsperarWeb }
        '_copiar' { if (-not (Calado { Compor up -d --no-build --wait db })) { throw 'O banco não ligou.' }; Write-Host "    $(CopiarBanco "cashfood-antes-de-atualizar-$(Get-Date -Format 'yyyyMMdd-HHmmss')")" }
        'ajuda' { Ajuda }
        default { Ajuda; throw "Comando desconhecido: $Comando" }
    }
    if ($Atalho) { Start-Sleep 2 }
}
catch {
    Write-Host "Erro: $($_.Exception.Message)" -ForegroundColor Red
    if ($Atalho) { Read-Host 'Tecle Enter para fechar' | Out-Null }
    exit 1
}
