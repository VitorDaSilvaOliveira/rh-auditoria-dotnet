<#
.SYNOPSIS
    Publica uma versão da API num site do IIS com backup, verificação de saúde e rollback automático.

.DESCRIPTION
    Roteiro:
      1. extrai o pacote (.zip gerado pelo workflow de release) numa pasta temporária e confere o conteúdo;
      2. faz backup da versão atual do site;
      3. para a aplicação (app_offline.htm + parada do pool) para liberar os arquivos;
      4. copia a versão nova (robocopy /MIR) preservando o que é do servidor: appsettings.Production.json e logs;
      5. sobe a aplicação e consulta o /health até ficar "Healthy";
      6. se não ficar, volta o backup (rollback), confere a saúde de novo e termina com erro;
      7. mantém só os N backups mais recentes.

    -Modo IIS   : produção (para/sobe o Application Pool com WebAdministration).
    -Modo Local : simulação sem IIS, para validar o roteiro numa máquina de desenvolvimento
                  (sobe a API com Kestrel a partir da pasta do site). Rode sem canalizar a saída
                  (| Select-String etc.): a API iniciada herda o pipe e o chamador fica esperando.

    Compatível com Windows PowerShell 5.1 (padrão no Windows Server).

.EXAMPLE
    .\deploy-iis.ps1 -Pacote .\rh-auditoria-v1.2.0.zip -PastaSite D:\sites\rh-auditoria `
        -PoolIIS rh-auditoria -UrlHealth https://rh.exemplo.local/health
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Pacote,
    [Parameter(Mandatory)] [string] $PastaSite,
    [Parameter(Mandatory)] [string] $UrlHealth,
    [ValidateSet('IIS', 'Local')] [string] $Modo = 'IIS',
    [string] $PoolIIS = '',
    [string] $PastaBackups = '',
    [int] $ManterBackups = 5,
    [int] $TimeoutHealthSegundos = 60,
    [string] $UrlsModoLocal = 'http://localhost:5099'
)

$ErrorActionPreference = 'Stop'
$DllPrincipal = 'RhAuditoria.Api.dll'
$ArquivosDoServidor = @('appsettings.Production.json', 'app_offline.htm')   # nunca sobrescritos/apagados pelo deploy
$PastasDoServidor = @('logs')

if (-not $PastaBackups) { $PastaBackups = Join-Path (Split-Path $PastaSite -Parent) ((Split-Path $PastaSite -Leaf) + '-backups') }
$ArquivoPidLocal = Join-Path $PastaBackups 'app-local.pid'

function Escrever([string] $mensagem) { Write-Host ("[{0:HH:mm:ss}] {1}" -f (Get-Date), $mensagem) }

# ======================
# Parar / subir a aplicação
# ======================
function Parar-Aplicacao {
    # app_offline.htm: o ASP.NET Core Module descarrega a app e mostra esta página enquanto o deploy roda
    Set-Content -Path (Join-Path $PastaSite 'app_offline.htm') -Encoding UTF8 -Value '<html><body><h1>Atualizando o sistema</h1><p>Volte em instantes.</p></body></html>'

    if ($Modo -eq 'IIS') {
        if ($PoolIIS) {
            Import-Module WebAdministration
            if ((Get-WebAppPoolState -Name $PoolIIS).Value -ne 'Stopped') { Stop-WebAppPool -Name $PoolIIS }
            $limite = (Get-Date).AddSeconds(30)
            while ((Get-WebAppPoolState -Name $PoolIIS).Value -ne 'Stopped' -and (Get-Date) -lt $limite) { Start-Sleep -Milliseconds 500 }
        }
        Start-Sleep -Seconds 2
    }
    else {
        if (Test-Path $ArquivoPidLocal) {
            $processo = Get-Process -Id (Get-Content $ArquivoPidLocal) -ErrorAction SilentlyContinue
            if ($processo) { $processo | Stop-Process -Force; $processo.WaitForExit(10000) | Out-Null }
            Remove-Item $ArquivoPidLocal -Force
        }
    }
}

function Subir-Aplicacao {
    Remove-Item (Join-Path $PastaSite 'app_offline.htm') -Force -ErrorAction SilentlyContinue

    if ($Modo -eq 'IIS') {
        if ($PoolIIS) { Start-WebAppPool -Name $PoolIIS }
    }
    else {
        $processo = Start-Process -FilePath 'dotnet' -ArgumentList @($DllPrincipal, '--urls', $UrlsModoLocal) `
            -WorkingDirectory $PastaSite -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput (Join-Path $PastaBackups 'app-local.out.log') `
            -RedirectStandardError (Join-Path $PastaBackups 'app-local.err.log')
        Set-Content -Path $ArquivoPidLocal -Value $processo.Id
    }
}

function Aguardar-Saude {
    $limite = (Get-Date).AddSeconds($TimeoutHealthSegundos)
    while ((Get-Date) -lt $limite) {
        try {
            $resposta = Invoke-WebRequest -Uri $UrlHealth -UseBasicParsing -TimeoutSec 5
            if ($resposta.StatusCode -eq 200 -and $resposta.Content -eq 'Healthy') { return $true }
        }
        catch { }   # ainda subindo, ou 503 (Unhealthy): tenta de novo
        Start-Sleep -Seconds 2
    }
    return $false
}

function Copiar-Espelho([string] $origem, [string] $destino) {
    # /MIR espelha (apaga o que sobrou da versão anterior), menos o que é do servidor
    $argumentos = @($origem, $destino, '/MIR', '/R:3', '/W:2', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XF') + $ArquivosDoServidor + @('/XD') + $PastasDoServidor
    & robocopy @argumentos | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy falhou (código $LASTEXITCODE) copiando de '$origem' para '$destino'." }
}

# ======================
# 1) Conferir o pacote
# ======================
if (-not (Test-Path $Pacote)) { throw "Pacote não encontrado: $Pacote" }
$staging = Join-Path ([IO.Path]::GetTempPath()) ("deploy-rh-" + [guid]::NewGuid().ToString('N'))
Expand-Archive -Path $Pacote -DestinationPath $staging
foreach ($obrigatorio in @($DllPrincipal, 'web.config')) {
    if (-not (Test-Path (Join-Path $staging $obrigatorio))) { throw "Pacote inválido: falta $obrigatorio." }
}
Escrever "Pacote conferido: $(Split-Path $Pacote -Leaf)"

New-Item -ItemType Directory -Force -Path $PastaSite, $PastaBackups | Out-Null

# ======================
# 2) Backup da versão atual
# ======================
$backup = $null
if (Test-Path (Join-Path $PastaSite $DllPrincipal)) {
    $backup = Join-Path $PastaBackups ('backup-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    Copiar-Espelho $PastaSite $backup
    Escrever "Backup da versão atual: $backup"
}
else {
    Escrever 'Primeira publicação: não há versão anterior para backup.'
}

# ======================
# 3 a 5) Parar, copiar, subir, conferir
# ======================
try {
    Parar-Aplicacao
    Copiar-Espelho $staging $PastaSite
    Subir-Aplicacao
    Escrever "Versão nova copiada. Conferindo $UrlHealth ..."

    if (Aguardar-Saude) {
        Escrever 'DEPLOY OK: a versão nova está saudável.'
        Get-ChildItem $PastaBackups -Directory -Filter 'backup-*' | Sort-Object Name -Descending |
            Select-Object -Skip $ManterBackups | Remove-Item -Recurse -Force
        exit 0
    }
    Escrever 'A versão nova NÃO ficou saudável no tempo limite.'
}
catch {
    Escrever "Erro durante o deploy: $($_.Exception.Message)"
}
finally {
    Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
}

# ======================
# 6) Rollback
# ======================
if (-not $backup) {
    Escrever 'ROLLBACK impossível: era a primeira publicação. O site ficou com a versão nova com problema.'
    exit 1
}

Escrever "ROLLBACK: voltando $backup ..."
Parar-Aplicacao
Copiar-Espelho $backup $PastaSite
Subir-Aplicacao
if (Aguardar-Saude) { Escrever 'ROLLBACK OK: a versão anterior voltou e está saudável. O deploy FALHOU.' }
else { Escrever 'ROLLBACK FEITO, mas a versão anterior também não respondeu. Verifique o servidor AGORA.' }
exit 1
