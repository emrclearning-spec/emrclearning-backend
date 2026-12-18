<#
.SYNOPSIS
    Applies DB-First T-SQL migrations sequentially against Azure SQL / SQL Server.
.EXAMPLE
    .\Run-Migrations.ps1 -ServerInstance "yourserver.database.windows.net" -Database "OULearningHubDb" -Username "sqladmin" -Password $env:SQL_PASSWORD
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ServerInstance,

    [Parameter(Mandatory = $true)]
    [string]$Database,

    [Parameter(Mandatory = $true)]
    [string]$Username,

    [Parameter(Mandatory = $true)]
    [string]$Password
)

$ErrorActionPreference = 'Stop'
$migrationsDir = Join-Path $PSScriptRoot 'migrations'
$scripts = Get-ChildItem -Path $migrationsDir -Filter 'V*.sql' | Sort-Object Name

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw "sqlcmd is required to execute DB-First migrations. Install Microsoft SqlCmd tools or execute files in db/migrations sequentially."
}

foreach ($script in $scripts) {
    Write-Host "Applying migration $($script.Name)..." -ForegroundColor Cyan
    sqlcmd -S $ServerInstance -d $Database -U $Username -P $Password -N -C -b -i $script.FullName
    if ($LASTEXITCODE -ne 0) {
        throw "Migration failed on $($script.Name)."
    }
}

Write-Host "All DB-First migrations applied cleanly." -ForegroundColor Green
