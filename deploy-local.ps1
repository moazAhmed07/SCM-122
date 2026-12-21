$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
Set-Location -LiteralPath $root

$docker = Join-Path $env:LOCALAPPDATA "Programs\DockerDesktop\resources\bin\docker.exe"
$kubectl = Join-Path $env:LOCALAPPDATA "Programs\DockerDesktop\resources\bin\kubectl.exe"
$namespace = "scm-4122"

$logDirectory = Join-Path $root "logs"
New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
$logFile = Join-Path $logDirectory "task6c-deploy.log"
Start-Transcript -Path $logFile -Force | Out-Null

$failed = $false

try {
    if (-not (Test-Path $docker)) {
        throw "Docker CLI not found at: $docker"
    }

    if (-not (Test-Path $kubectl)) {
        throw "kubectl not found at: $kubectl"
    }

    $commit = (& git rev-parse --verify HEAD 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($commit)) {
        throw "Could not read the current Git commit. Commit the project first."
    }

    Write-Host "Running deployment for Git commit: $commit"

    Write-Host "Running Service B tests..."
    & dotnet test ".\ServiceB.Tests\ServiceB.Tests.csproj" --configuration Release
    if ($LASTEXITCODE -ne 0) {
        throw "Service B tests failed."
    }

    Write-Host "Building Service B image..."
    & $docker build -f ".\ServiceB\Dockerfile" -t "serviceb:1.0" .
    if ($LASTEXITCODE -ne 0) {
        throw "Service B image build failed."
    }

    Write-Host "Building Service A image..."
    & $docker build -f ".\ServiceA\Dockerfile" -t "servicea:1.0" .
    if ($LASTEXITCODE -ne 0) {
        throw "Service A image build failed."
    }

    Write-Host "Checking that both images are available locally..."
    & $docker image inspect --format "{{.RepoTags}}" "serviceb:1.0" "servicea:1.0"
    if ($LASTEXITCODE -ne 0) {
        throw "Could not find both images in the local Docker image store."
    }

    & $kubectl apply -f ".\k8s\namespace.yaml"
    if ($LASTEXITCODE -ne 0) {
        throw "Namespace apply failed."
    }

    $issuer = [Environment]::GetEnvironmentVariable("Jwt__Issuer", "Process")
    if ([string]::IsNullOrWhiteSpace($issuer)) {
        $issuer = [Environment]::GetEnvironmentVariable("Jwt__Issuer", "User")
    }

    $audience = [Environment]::GetEnvironmentVariable("Jwt__Audience", "Process")
    if ([string]::IsNullOrWhiteSpace($audience)) {
        $audience = [Environment]::GetEnvironmentVariable("Jwt__Audience", "User")
    }

    $key = [Environment]::GetEnvironmentVariable("Jwt__Key", "Process")
    if ([string]::IsNullOrWhiteSpace($key)) {
        $key = [Environment]::GetEnvironmentVariable("Jwt__Key", "User")
    }

    if ([string]::IsNullOrWhiteSpace($issuer) -or
        [string]::IsNullOrWhiteSpace($audience) -or
        [string]::IsNullOrWhiteSpace($key)) {
        throw "JWT environment variables are missing. No JWT values are stored in this script."
    }

    $secretYaml = & $kubectl create secret generic scm-jwt `
        --namespace $namespace `
        "--from-literal=Jwt__Issuer=$issuer" `
        "--from-literal=Jwt__Audience=$audience" `
        "--from-literal=Jwt__Key=$key" `
        --dry-run=client `
        -o yaml

    if ($LASTEXITCODE -ne 0) {
        throw "Could not prepare the JWT Secret."
    }

    $secretYaml | & $kubectl apply -f -
    if ($LASTEXITCODE -ne 0) {
        throw "Could not apply the JWT Secret."
    }

    & $kubectl apply -f ".\k8s\serviceb.yaml"
    if ($LASTEXITCODE -ne 0) {
        throw "Service B deployment failed."
    }

    & $kubectl apply -f ".\k8s\servicea.yaml"
    if ($LASTEXITCODE -ne 0) {
        throw "Service A deployment failed."
    }

    & $kubectl rollout restart deployment/serviceb --namespace $namespace
    if ($LASTEXITCODE -ne 0) {
        throw "Could not restart Service B deployment."
    }

    & $kubectl rollout status deployment/serviceb --namespace $namespace --timeout=180s
    if ($LASTEXITCODE -ne 0) {
        throw "Service B rollout did not complete."
    }

    & $kubectl rollout restart deployment/servicea --namespace $namespace
    if ($LASTEXITCODE -ne 0) {
        throw "Could not restart Service A deployment."
    }

    & $kubectl rollout status deployment/servicea --namespace $namespace --timeout=180s
    if ($LASTEXITCODE -ne 0) {
        throw "Service A rollout did not complete."
    }

    & $kubectl get pods,services --namespace $namespace
    if ($LASTEXITCODE -ne 0) {
        throw "Could not list the deployed resources."
    }

    Write-Host "Deployment completed successfully."
    Write-Host "Execution log: $logFile"
}
catch {
    Write-Host "DEPLOYMENT FAILED: $($_.Exception.Message)" -ForegroundColor Red
    $failed = $true
}
finally {
    Stop-Transcript | Out-Null
}

if ($failed) {
    exit 1
}