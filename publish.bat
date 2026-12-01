if (Test-Path .\publish) { Remove-Item .\publish -Recurse -Force }
dotnet publish .\ComplectGroup.Web\ComplectGroup.Web.csproj -c Release -r win-x64 --self-contained true -o .\publish