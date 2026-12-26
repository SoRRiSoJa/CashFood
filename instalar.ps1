# Instala ou atualiza o CashFood no Windows 10 e 11.
#   irm https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.ps1 | iex
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/SoRRiSoJa/CashFood/prd/instalar.ps1))) -Demo
# Rodar de novo atualiza o programa e mantém os dados. Sem BOM: o "iex" não o aceita no começo do texto.
param(
    [string]$Modo,             # desktop (padrão): ícone e navegador; servidor: atende pela rede
    [switch]$Demo,             # começa com um restaurante de exemplo
    [switch]$Rede,             # no desktop, aceita tablets e celulares da mesma rede
    [string]$Senha,            # senha do admin; sem ela, uma aleatória aparece no fim
    [string]$Porta,            # porta das telas (padrão: 5190)
    [string]$Dominio,          # servidor: endereço da equipe, com HTTPS automático
    [string]$DominioEntregas,  # endereço do entregador e do cliente, com HTTPS automático
    [string]$Backups,          # onde guardar as cópias diárias do banco
    [string]$Pasta,            # onde instalar
    [string]$Versao,           # branch ou tag do GitHub (padrão: prd)
    [switch]$Sim               # não pergunta nada; aceita instalar o Docker
)

& {
    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $false
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $repo = 'SoRRiSoJa/CashFood'
    $nome = if ($env:CASHFOOD_NOME) { $env:CASHFOOD_NOME } else { 'cashfood' }
    $utf8 = New-Object Text.UTF8Encoding $false

    function Passo($texto) { Write-Host '• ' -ForegroundColor Green -NoNewline; Write-Host $texto }
    function Ler($chave) {
        if (Test-Path $arquivoEnv) { foreach ($linha in [IO.File]::ReadAllLines($arquivoEnv)) { if ($linha.StartsWith("$chave=")) { return $linha.Substring($chave.Length + 1) } } }
    }
    function Gravar($chave, $valor) {
        $linhas = @(if (Test-Path $arquivoEnv) { [IO.File]::ReadAllLines($arquivoEnv) | Where-Object { -not $_.StartsWith("$chave=") } }) + "$chave=$valor"
        [IO.File]::WriteAllText($arquivoEnv, ($linhas -join "`n") + "`n", $utf8)
    }
    function Segredo([int]$bytes) {
        $b = New-Object byte[] $bytes
        $g = [Security.Cryptography.RandomNumberGenerator]::Create(); $g.GetBytes($b); $g.Dispose()
        -join ($b | ForEach-Object { $_.ToString('x2') })
    }
    function PortaLivre([int]$numero) {
        # Conectar acha quem já atende; abrir acha as faixas que o Windows reserva.
        $c = New-Object Net.Sockets.TcpClient
        try { $c.Connect('127.0.0.1', $numero); return $false } catch { } finally { $c.Close() }
        try { $l = New-Object Net.Sockets.TcpListener ([Net.IPAddress]::Loopback), $numero; $l.Start(); $l.Stop(); return $true } catch { return $false }
    }
    function Docker5([scriptblock]$bloco) { $ErrorActionPreference = 'Continue'; & $bloco 2>&1 | Out-Null; return $LASTEXITCODE -eq 0 }
    # Outro processo: assim a saída vai inteira para o registro e um "exit" lá dentro não fecha esta janela.
    function Cashfood([string]$app, [string[]]$argumentos, [string]$registro) {
        $ErrorActionPreference = 'Continue'
        $env:CASHFOOD_APP = $app
        $ps = (Get-Process -Id $PID).Path
        if ($ps -notmatch '(powershell|pwsh)(\.exe)?$') { $ps = 'powershell' } # o ISE e outros programas não aceitam -File
        $script = Join-Path (Join-Path $app 'instalador') 'cashfood.ps1'
        if ($registro) { & $ps -NoProfile -ExecutionPolicy Bypass -File $script @argumentos *> $registro } else { & $ps -NoProfile -ExecutionPolicy Bypass -File $script @argumentos | Out-Host }
        $certo = $LASTEXITCODE -eq 0
        Remove-Item Env:CASHFOOD_APP -ErrorAction SilentlyContinue
        return $certo
    }
    function CriarAtalho([string]$destino) {
        $atalho = (New-Object -ComObject WScript.Shell).CreateShortcut($destino)
        $atalho.TargetPath = 'powershell.exe'
        $atalho.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $Pasta 'app\instalador\cashfood.ps1')`" iniciar -Atalho"
        $atalho.WorkingDirectory = $Pasta
        $atalho.IconLocation = Join-Path $Pasta 'app\instalador\cashfood.ico'
        $atalho.Description = 'Gestão do restaurante'
        $atalho.Save()
    }

    try {
        # Tudo é conferido antes de mexer no computador.
        if (-not $Pasta) { $Pasta = Join-Path $env:LOCALAPPDATA 'CashFood' }
        $Pasta = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Pasta)
        if ($Backups) { $Backups = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Backups) }
        $arquivoEnv = Join-Path $Pasta '.env'
        # Depois de uma falha, rodar de novo continua a instalação. Um .env sem a marca veio de instalação manual: tem dados.
        $atualizando = (Test-Path $arquivoEnv) -and (Ler 'CASHFOOD_PRONTO') -ne 'nao'
        if (-not $Modo) { $Modo = Ler 'CASHFOOD_MODO' }
        if (-not $Modo) { $Modo = if ($Dominio) { 'servidor' } else { 'desktop' } }
        if (-not $Versao) { $Versao = Ler 'CASHFOOD_VERSAO' }
        if (-not $Versao) { $Versao = 'prd' }
        if ($Modo -notin 'desktop', 'servidor') { throw '-Modo aceita desktop ou servidor' }
        if ($Modo -eq 'desktop' -and $Dominio) { throw '-Dominio é do modo servidor. Para as entregas na rua, use -DominioEntregas' }
        if ($Senha -and $Senha -notmatch '^[A-Za-z0-9._-]{8,}$') { throw 'A senha precisa de 8 ou mais letras, números, ponto, hífen ou sublinhado.' }
        if ($Porta -and $Porta -notmatch '^[0-9]{2,5}$') { throw "Porta inválida: $Porta" }
        foreach ($d in $Dominio, $DominioEntregas) { if ($d -and $d -notmatch '^([A-Za-z0-9-]+\.)+[A-Za-z]{2,}$') { throw "Domínio inválido: $d. Informe sem https://, como loja.exemplo.com.br" } }
        if ($Dominio -and $Dominio -eq $DominioEntregas) { throw 'O domínio da equipe e o das entregas precisam ser diferentes.' }
        if ($Versao -notmatch '^[A-Za-z0-9._/-]+$') { throw "Versão inválida: $Versao" }

        Write-Host ''
        Write-Host $(if ($atualizando) { "Atualizando o CashFood em $Pasta" } else { "Instalando o CashFood ($Modo) em $Pasta" })
        Write-Host ''

        # ------------------------------------------------------ Docker
        if ((Get-Command docker -ErrorAction SilentlyContinue) -and (Docker5 { docker compose version })) { Passo 'Docker encontrado' }
        else {
            if (-not (Get-Command winget -ErrorAction SilentlyContinue)) { throw 'Instale o Docker Desktop (https://docs.docker.com/desktop/setup/install/windows-install/), reinicie o computador e rode esta linha de novo.' }
            if (-not $Sim -and (Read-Host 'O CashFood precisa do Docker Desktop. Instalar agora? [s/N]') -notmatch '^[sS]') { throw 'Instalação cancelada.' }
            Passo 'Instalando o Docker Desktop (o Windows vai pedir autorização)'
            winget install --exact --id Docker.DockerDesktop --accept-package-agreements --accept-source-agreements | Out-Host
            if ($LASTEXITCODE -ne 0) { throw 'O Docker Desktop não foi instalado. Veja https://docs.docker.com/desktop/setup/install/windows-install/' }
            Write-Host ''
            Write-Host 'Falta pouco:' -ForegroundColor Yellow
            Write-Host '  1. Reinicie o computador.'
            Write-Host '  2. Abra o Docker Desktop, aceite os termos e espere ele ligar.'
            Write-Host '  3. Rode esta mesma linha de novo para terminar a instalação.'
            return
        }

        # ------------------------------------------------------ programa
        Passo "Baixando a versão $Versao"
        New-Item -ItemType Directory -Force $Pasta | Out-Null
        $novo = Join-Path $Pasta 'app.novo'; $app = Join-Path $Pasta 'app'; $antigo = Join-Path $Pasta 'app.antigo'
        $zip = Join-Path $Pasta 'pacote.zip'; $extraido = Join-Path $Pasta 'pacote'
        Remove-Item $novo, $extraido -Recurse -Force -ErrorAction SilentlyContinue
        if ($env:CASHFOOD_PACOTE) { Copy-Item $env:CASHFOOD_PACOTE $zip }
        else {
            try { Invoke-WebRequest "https://codeload.github.com/$repo/zip/$Versao" -OutFile $zip -UseBasicParsing }
            catch { throw "Não consegui baixar a versão $Versao. Confira a internet e o nome da versão." }
        }
        Expand-Archive $zip $extraido -Force
        Move-Item (Get-ChildItem $extraido -Directory | Select-Object -First 1).FullName $novo
        Remove-Item $zip, $extraido -Recurse -Force
        if (-not (Test-Path (Join-Path $novo 'instalador/cashfood.ps1'))) { throw "A versão $Versao não tem instalador." }
        $env:CASHFOOD_PASTA = $Pasta

        # ------------------------------------------------------ configuração
        $admin = $null
        if ($atualizando) {
            if ($Senha) { Write-Host '    A senha do admin já existe: -Senha foi ignorada. Troque em Ajustes > Usuários.' }
            if ($Demo) { Write-Host '    O restaurante de exemplo só entra em instalação nova: -Demo foi ignorada.' }
            if (-not (Cashfood $novo '_docker')) { throw 'O Docker não está respondendo.' }
        }
        else {
            $retomada = Test-Path $arquivoEnv
            if (-not $retomada) { Gravar 'COMPOSE_PROJECT_NAME' $nome; Gravar 'CASHFOOD_PRONTO' 'nao' }
            if (-not (Cashfood $novo '_docker')) { if (-not $retomada) { Remove-Item $arquivoEnv -Force }; throw 'O Docker não está respondendo.' }
            if ($retomada) { Cashfood $novo 'parar' (Join-Path $Pasta 'instalacao.log') | Out-Null } # solta as portas que são nossas
            else {
                # Sem o .env antigo, o banco que já existe não abre. Melhor parar do que criar outro por cima.
                if (Docker5 { docker volume inspect "${nome}_dados" }) {
                    Remove-Item $arquivoEnv -Force
                    throw "Já existe um banco do CashFood neste computador (volume ${nome}_dados), mas não o arquivo de senhas dele. Copie o .env da instalação antiga para $arquivoEnv e rode de novo. Nada foi alterado."
                }
                Gravar 'DB_SENHA' (Segredo 24); Gravar 'JWT_CHAVE' (Segredo 32); Gravar 'ADMIN_SENHA' $(if ($Senha) { $Senha } else { Segredo 6 })
                Gravar 'DEMO' $(if ($Demo) { 'true' } else { 'false' }); Gravar 'SWAGGER' 'false'
            }
            $admin = Ler 'ADMIN_SENHA'
            foreach ($v in @(@('WEB', 5190), @('API', 5180), @('DB', 5433), @('PUBLICO', 5195))) {
                $p = $v[1]
                if ($v[0] -eq 'WEB' -and $Porta) { if (-not (PortaLivre $Porta)) { throw "A porta $Porta já está em uso. Rode de novo com outra em -Porta." }; $p = $Porta }
                else { while (-not (PortaLivre $p)) { $p += 100 } } # de 100 em 100, um serviço nunca cai na porta do outro
                Gravar "$($v[0])_PORTA" $p
            }
            $Porta = ''
        }
        Gravar 'CASHFOOD_MODO' $Modo; Gravar 'CASHFOOD_VERSAO' $Versao
        if (-not (Ler 'COMPOSE_PROJECT_NAME')) { Gravar 'COMPOSE_PROJECT_NAME' $nome }
        $nome = Ler 'COMPOSE_PROJECT_NAME'
        if (-not (Ler 'WEB_PORTA')) { Gravar 'WEB_PORTA' 5190 }
        if ($Porta -and $Porta -ne (Ler 'WEB_PORTA')) { if (-not (PortaLivre $Porta)) { throw "A porta $Porta já está em uso." }; Gravar 'WEB_PORTA' $Porta }
        if ($Backups) { Gravar 'CASHFOOD_BACKUPS' $Backups }
        if ($Dominio) { Gravar 'DOMINIO_EQUIPE' $Dominio }
        if ($DominioEntregas) { Gravar 'DOMINIO' $DominioEntregas; Gravar 'PUBLICO_URL' "https://$DominioEntregas" }
        if ($Dominio -or $DominioEntregas) { Gravar 'COMPOSE_PROFILES' 'internet' }
        if (Ler 'DOMINIO_EQUIPE') { Gravar 'WEB_ENDERECO' '127.0.0.1'; Gravar 'EQUIPE_ATRAS_DE_PROXY' 'true' } # só o HTTPS chega às telas
        elseif ($Modo -eq 'servidor' -or $Rede) { Gravar 'WEB_ENDERECO' '0.0.0.0' }
        elseif (-not (Ler 'WEB_ENDERECO')) { Gravar 'WEB_ENDERECO' $(if ($atualizando) { '0.0.0.0' } else { '127.0.0.1' }) }

        # ------------------------------------------------------ montagem
        if ($atualizando -and (Docker5 { docker volume inspect "${nome}_dados" })) {
            Passo 'Guardando uma cópia do banco'
            if (-not (Cashfood $novo '_copiar')) { throw 'Não consegui copiar o banco. A atualização parou e nada mudou.' }
        }
        $registro = Join-Path $Pasta 'instalacao.log'
        Passo 'Montando o sistema (na primeira vez baixa cerca de 1 GB e pode levar vários minutos)'
        # Monta na pasta nova: se falhar, a versão em uso nem foi tocada.
        if (-not (Cashfood $novo '_montar' $registro)) {
            Get-Content $registro -Tail 15 | Write-Host
            if (Test-Path $app) { Write-Host '    A versão anterior continua funcionando.' }
            throw "A montagem falhou. O registro completo está em $registro"
        }
        Remove-Item $antigo -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $app) { Move-Item $app $antigo }
        Move-Item $novo $app

        $comando = $null
        $apps = Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps' # já faz parte do PATH no Windows 10 e 11
        if (Test-Path $apps) {
            $comando = Join-Path $apps "$nome.cmd"
            # A pasta pode ter acento (C:\Users\João), e a página de código do terminal varia: lê a linha como UTF-8 e devolve a original.
            $linhas = '@echo off', 'setlocal', 'for /f "tokens=2 delims=:" %%a in (''chcp'') do set "CF_PAGINA=%%a"', 'chcp 65001 >nul',
                "set `"CF_PASTA=$($Pasta.Replace('%', '%%'))`"", 'chcp %CF_PAGINA% >nul',
                'powershell -NoProfile -ExecutionPolicy Bypass -File "%CF_PASTA%\app\instalador\cashfood.ps1" %* & exit /b'
            [IO.File]::WriteAllText($comando, ($linhas -join "`r`n") + "`r`n", $utf8)
            Gravar 'CASHFOOD_COMANDO' $comando
        }
        Passo 'Ligando'
        if (-not (Cashfood $app '_subir' $registro)) { Get-Content $registro -Tail 15 | Write-Host; throw "O sistema não ligou. Seus dados estão guardados. O registro está em $registro" }
        Remove-Item $antigo -Recurse -Force -ErrorAction SilentlyContinue
        if ($Modo -eq 'desktop' -and $env:OS -eq 'Windows_NT') {
            $mesa = Join-Path ([Environment]::GetFolderPath('Desktop')) 'CashFood.lnk'
            $menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'CashFood.lnk'
            CriarAtalho $mesa; Gravar 'CASHFOOD_ATALHO' $mesa
            CriarAtalho $menu; Gravar 'CASHFOOD_ATALHO2' $menu
        }
        if (-not $atualizando) { Cashfood $app 'backup' $registro | Out-Null }
        Gravar 'CASHFOOD_PRONTO' 'sim'

        # ------------------------------------------------------ resumo
        $porta = Ler 'WEB_PORTA'; $equipe = Ler 'DOMINIO_EQUIPE'; $copias = Ler 'CASHFOOD_BACKUPS'
        $chamada = if ($comando) { $nome } else { "powershell -ExecutionPolicy Bypass -File `"$app\instalador\cashfood.ps1`"" }
        Write-Host ''
        Write-Host $(if ($atualizando) { 'CashFood atualizado e no ar.' } else { 'CashFood instalado e no ar.' }) -ForegroundColor Green
        Write-Host ''
        if ($Modo -eq 'desktop') {
            Write-Host '  Para começar o dia   clique em CashFood, na área de trabalho ou no menu Iniciar'
            Write-Host "                       ou rode: $chamada"
        }
        else { Write-Host "  Liga junto com o Docker. Para ligar à mão: $chamada" }
        Write-Host "  Endereço             $(if ($equipe) { "https://$equipe" } else { "http://localhost:$porta" })"
        if ((Ler 'WEB_ENDERECO') -eq '0.0.0.0') { Write-Host "  Outros aparelhos     http://IP-DESTE-COMPUTADOR:$porta (na mesma rede; veja o IP com ipconfig)" }
        if (Ler 'DOMINIO') { Write-Host "  Entregas             https://$(Ler 'DOMINIO')" }
        if ($admin) { Write-Host '  Usuário              admin'; Write-Host "  Senha                $admin  (anote e troque em Ajustes > Usuários)" }
        Write-Host ''
        Write-Host "  Desligar             $chamada parar   (ou só desligue o computador: os dados ficam guardados)"
        Write-Host "  Atualizar            $chamada atualizar"
        Write-Host "  Cópias do banco      $(if ($copias) { $copias } else { Join-Path $Pasta 'backups' })"
        Write-Host "  Outros comandos      $chamada ajuda"
        if (Ler 'COMPOSE_PROFILES') { Write-Host ''; Write-Host '  O domínio precisa apontar para este servidor, com as portas 80 e 443 abertas.' }
        Write-Host ''
        $global:LASTEXITCODE = 0
    }
    catch {
        foreach ($resto in 'app.novo', 'pacote', 'pacote.zip') { if ($Pasta) { Remove-Item (Join-Path $Pasta $resto) -Recurse -Force -ErrorAction SilentlyContinue } }
        Write-Host ''
        Write-Host "Erro: $($_.Exception.Message)" -ForegroundColor Red
        $global:LASTEXITCODE = 1
    }
    finally { Remove-Item Env:CASHFOOD_PASTA -ErrorAction SilentlyContinue }
}
