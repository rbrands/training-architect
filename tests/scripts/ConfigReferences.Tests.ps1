$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$fixture = Join-Path ([System.IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$originalExitCode = $global:LASTEXITCODE

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

function Invoke-Setup {
    param([string]$ExpectedError)
    $failure = $null
    try { & (Join-Path $fixture 'setup.ps1') -Secrets *>&1 | Out-Null }
    catch { $failure = $_.Exception.Message }
    if ($ExpectedError) {
        Assert-True ($null -ne $failure -and $failure -like $ExpectedError) "Expected '$ExpectedError', got '$failure'."
    }
    elseif ($failure) { throw $failure }
    return $failure
}

function Reset-Fixture {
    $script:state = @{
        OpCalls = 0
        LastReference = $null
        FailResolution = $false
        DotnetWrites = 0
        DotnetArguments = [System.Collections.Generic.List[object]]::new()
    }
    $script:config = @{
        SubscriptionId = 'test-subscription'
        CentralResourceGroupName = '__CENTRAL_RESOURCE_GROUP__'
        AppInsightsName = '__APP_INSIGHTS_NAME__'
        TenantId = 'test-tenant'
        ClientId = 'test-client'
        KeyVaultName = 'test-vault'
        CertName = 'test-cert'
        CosmosEndpointUri = 'https://example.com'
        CosmosDatabaseId = 'test-db'
        CosmosContainerName = 'test-container'
        StorageBlobEndpoint = 'https://example.com'
        SyncfusionLicenseKey = 'literal-license'
        SiteUrl = 'https://example.com'
        Author = 'Test Author'
        McpAthleteDataEndpoint = 'https://example.com'
        McpAthleteDataTimeoutSeconds = '300'
        McpAthleteDataConnectionTimeoutSeconds = '30'
        McpAthleteDataMaxRetryAttempts = '2'
        FoundryProjectEndpoint = 'https://example.com'
        FoundryProjectAgentName = 'test-agent@1'
        FoundryProjectStagingAgentName = 'op://Unused/Staging/Agent'
    }
    Save-Config
}

function Save-Config {
    $config | Export-Clixml (Join-Path $fixture 'config.xml')
}

function op {
    $state.OpCalls++
    $state.LastReference = $args[-1]
    if ($state.FailResolution) {
        $global:LASTEXITCODE = 1
        return 'TEST_SECRET_SHOULD_NOT_LEAK'
    }
    $global:LASTEXITCODE = 0
    return 'resolved-test-license'
}

function dotnet {
    $arguments = @($args)
    $state.DotnetArguments.Add($arguments)
    $global:LASTEXITCODE = 0
    Assert-True ($arguments[0] -eq 'user-secrets') 'Unexpected dotnet operation.'
    if ($arguments[1] -eq 'list') {
        return "//BEGIN`n$(@{ FoundryProjectAgentName = 'test-agent@1' } | ConvertTo-Json)`n//END"
    }
    Assert-True ($arguments[1] -eq 'set') 'Unexpected user-secrets command.'
    $state.DotnetWrites++
}

function az { throw 'Azure CLI must not be invoked by the local secrets test.' }
function gh { throw 'GitHub CLI must not be invoked by the local secrets test.' }

try {
    New-Item $fixture -ItemType Directory | Out-Null
    Copy-Item (Join-Path $repoRoot 'setup.ps1') (Join-Path $fixture 'setup.ps1')
    Set-Content (Join-Path $fixture 'config.ps1') '$config = Import-Clixml (Join-Path $PSScriptRoot "config.xml")'
    New-Item (Join-Path $fixture 'src/TrainingArchitect') -ItemType Directory -Force | Out-Null

    Reset-Fixture
    $config.SyncfusionLicenseKey = 'op://Development/Training Architect/Syncfusion License Key'
    Save-Config
    Invoke-Setup
    $licenseWrite = @($state.DotnetArguments | Where-Object { $_ -contains 'Syncfusion:LicenseKey' })[0]
    Assert-True ($state.OpCalls -eq 1 -and $state.LastReference -eq 'op://Development/Training Architect/Syncfusion License Key') 'The requested reference was not resolved exactly once.'
    Assert-True ($licenseWrite -and $licenseWrite[3] -eq 'resolved-test-license') 'The resolved value was not written to user-secrets.'
    Assert-True ($state.DotnetWrites -gt 0) 'Local secrets were not written.'

    Reset-Fixture
    $config.SyncfusionLicenseKey = 'op://Development/Training Architect/Syncfusion License Key'
    $state.FailResolution = $true
    Save-Config
    $failure = Invoke-Setup '*Could not resolve the 1Password reference*'
    Assert-True ($failure -notlike '*TEST_SECRET_SHOULD_NOT_LEAK*') 'The resolver exposed command output.'
    Assert-True ($state.DotnetWrites -eq 0) 'A failed resolution still wrote local secrets.'

    Reset-Fixture
    $config.SyncfusionLicenseKey = 'op:invalid-reference'
    Save-Config
    Invoke-Setup '*Invalid 1Password reference*'
    Assert-True ($state.OpCalls -eq 0 -and $state.DotnetWrites -eq 0) 'A malformed reference reached a CLI or wrote secrets.'

    Reset-Fixture
    Invoke-Setup
    Assert-True ($state.OpCalls -eq 0) 'An unused 1Password reference was resolved.'
    Write-Host 'PASS: 1Password config references resolve safely for selected setup targets.'
}
finally {
    Remove-Item $fixture -Recurse -Force -ErrorAction SilentlyContinue
    $global:LASTEXITCODE = $originalExitCode
}
