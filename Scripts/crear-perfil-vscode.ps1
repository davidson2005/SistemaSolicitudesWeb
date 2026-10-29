# Crea (o actualiza) el perfil "SistemaSolicitudes" de VS Code con las extensiones del proyecto
# y abre el proyecto con ese perfil. Uso: desde la carpeta del proyecto
#   powershell -ExecutionPolicy Bypass -File Scripts\crear-perfil-vscode.ps1

$perfil = "SistemaSolicitudes"
$raiz = Split-Path -Parent $PSScriptRoot
$extensiones = @(
    "ms-dotnettools.csdevkit",
    "ms-dotnettools.csharp",
    "ms-dotnettools.vscode-dotnet-runtime",
    "ms-mssql.mssql",
    "postman.postman-for-vscode",
    "editorconfig.editorconfig",
    "eamodio.gitlens",
    "pkief.material-icon-theme",
    "esbenp.prettier-vscode"
)

if (-not (Get-Command code -ErrorAction SilentlyContinue)) {
    Write-Error "No se encontró el comando 'code'. Instala VS Code y marca 'Agregar a PATH'."
    exit 1
}

# "code --install-extension" no crea el perfil: primero se abre el proyecto con el perfil para crearlo
code --profile $perfil $raiz
Start-Sleep -Seconds 5

foreach ($ext in $extensiones) {
    Write-Host "Instalando $ext en el perfil $perfil..."
    code --profile $perfil --install-extension $ext --force
}

# Herramienta de migraciones de EF Core (global, no depende del perfil)
if (-not (dotnet tool list -g | Select-String "dotnet-ef")) {
    dotnet tool install -g dotnet-ef
}

Write-Host "Listo. Perfil $perfil con sus extensiones. Si VS Code ya estaba abierto, recárgalo (Ctrl+Shift+P > Reload Window)."
