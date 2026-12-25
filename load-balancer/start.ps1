param([switch]$Console, [switch]$Check)

$ErrorActionPreference = 'Stop'
$serverRoot = Join-Path $PSScriptRoot '..\socket-server\Server'
$serverDll = Join-Path $serverRoot 'bin\Release\net10.0\Server.dll'
$proxyDll = Join-Path $PSScriptRoot 'Proxy\bin\Release\net10.0\Proxy.dll'
$dashboardDll = Join-Path $PSScriptRoot 'Dashboard\bin\Release\net10.0-windows\Dashboard.dll'
$proxyConfig = Join-Path $PSScriptRoot 'Proxy\appsettings.json'
$options = Get-Content -LiteralPath $proxyConfig -Raw -Encoding UTF8 | ConvertFrom-Json
$server = Get-Content -LiteralPath (Join-Path $serverRoot 'appsettings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$children = @()
$configs = @()

function Start-RetailNode([string]$Dll, [string]$Config) {
    Start-Process -FilePath 'dotnet' -ArgumentList @("`"$Dll`"", "`"$Config`"") -WindowStyle Hidden -PassThru
}

function Wait-RetailEndpoint([System.Diagnostics.Process]$Process, [int]$Port) {
    for ($i = 0; $i -lt 60; $i++) {
        if ($Process.HasExited) { throw "Startup failed on port $Port. Check configuration and port availability." }
        $peer = [Net.Sockets.TcpClient]::new()
        try {
            if ($peer.ConnectAsync('127.0.0.1', $Port).Wait(200)) {
                $peer.ReceiveTimeout = 2000
                $stream = $peer.GetStream()
                $data = [Text.Encoding]::UTF8.GetBytes('{"type":"health"}' + "`n")
                $stream.Write($data, 0, $data.Length)
                $reply = [IO.StreamReader]::new($stream).ReadLine() | ConvertFrom-Json
                if ($reply.type -eq 'health' -and $reply.success) { return }
            }
        } catch {
            # The worker can still be starting up.
        } finally {
            $peer.Dispose()
        }
        Start-Sleep -Milliseconds 100
    }
    throw "Health check timed out on port $Port."
}

if ($options.ListenAddress -ne '127.0.0.1' -or
    @($options.Servers | Where-Object { $_.Address -ne '127.0.0.1' }).Count) {
    throw 'start.ps1 is for a local cluster on 127.0.0.1 only.'
}

$ports = @($options.Port) + @($options.Servers.Port)
if (@($ports | Sort-Object -Unique).Count -ne $ports.Count) { throw 'Duplicate port.' }
$listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
foreach ($port in $ports) {
    if ($listeners.Port -contains $port) { throw "TCP port $port is already in use. Stop the standalone server first." }
}

dotnet build (Join-Path $PSScriptRoot 'LoadBalancer.slnx') -c Release --nologo
if ($LASTEXITCODE) { throw 'Build failed.' }
try {
    foreach ($node in $options.Servers) {
        $server.ListenAddress = $node.Address
        $server.Port = $node.Port
        # Leave one connection available to the health probe even at full load.
        $server.MaxConnections = [int]$node.MaxConnections + 1
        $config = [IO.Path]::GetTempFileName()
        $configs += $config
        [IO.File]::WriteAllText($config, ($server | ConvertTo-Json))
        $worker = Start-RetailNode $serverDll $config
        $children += $worker
        Wait-RetailEndpoint $worker $node.Port
        Write-Host "Socket server $($node.Port) ready (PID $($worker.Id))"
    }
    if ($Check) {
        $proxy = Start-RetailNode $proxyDll $proxyConfig
        $children += $proxy
        Wait-RetailEndpoint $proxy $options.Port
        Write-Host "TCP proxy $($options.Port) ready. Local check passed."
    } elseif ($Console) {
        dotnet $proxyDll $proxyConfig
        if ($LASTEXITCODE) { throw 'Proxy stopped with an error.' }
    } else {
        dotnet $dashboardDll $proxyConfig
        if ($LASTEXITCODE) { throw 'Dashboard stopped with an error.' }
    }
} finally {
    foreach ($child in $children) {
        if (-not $child.HasExited) { $child.Kill(); $child.WaitForExit() }
        $child.Dispose()
    }
    foreach ($config in $configs) { Remove-Item -LiteralPath $config -ErrorAction SilentlyContinue }
}
