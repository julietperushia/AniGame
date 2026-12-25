# AniGame Battle Log Analyzer: container image for online hosting (Render's free plan, set up by render.yaml at the repo root).
# Build from the ROOT of the AniGame repo, so the talent data can be copied in:
#   docker build -f Tools/BattleLogAnalyzer/Dockerfile -t battle-log-analyzer .
#   docker run -p 10000:10000 battle-log-analyzer      ->  http://localhost:10000/  and  /swagger
# The repo-root .dockerignore keeps the build context to the files used here.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
# Same layout as the repo: the Battle Simulator (Tools/BattleSim) compiles the game's battle code from Assets/Scripts.
COPY Tools/BattleLogAnalyzer/BattleLogAnalyzer.csproj Tools/BattleLogAnalyzer/
COPY Tools/BattleSim/BattleSim.csproj Tools/BattleSim/
RUN dotnet restore Tools/BattleLogAnalyzer/BattleLogAnalyzer.csproj
COPY Tools/BattleLogAnalyzer/ Tools/BattleLogAnalyzer/
COPY Tools/BattleSim/ Tools/BattleSim/
COPY Assets/Scripts/Card/ Assets/Scripts/Card/
COPY Assets/Scripts/Talents/ Assets/Scripts/Talents/
COPY Assets/Scripts/Battle/ Assets/Scripts/Battle/
COPY Assets/Scripts/Rules/ Assets/Scripts/Rules/
COPY Assets/Scripts/Data/CardDatabase.cs Assets/Scripts/Data/CardInstance.cs Assets/Scripts/Data/
RUN dotnet publish Tools/BattleLogAnalyzer/BattleLogAnalyzer.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out ./
# The game data the analyzer reads, at the same paths as in the Unity project (talent assets and scripts for
# class names / series / [LowerIsBetter] marks, the library groups, GameBalance and the game version). Nothing else.
# The 1v1 talent matrix, when committed, is in this tool's data/ folder (published with the app).
COPY ["Assets/Scriptable Objects/Talent", "/app/game/Assets/Scriptable Objects/Talent"]
COPY ["Assets/Scripts/Talents", "/app/game/Assets/Scripts/Talents"]
COPY ["Assets/Scripts/Card/TalentCatalog.cs", "/app/game/Assets/Scripts/Card/TalentCatalog.cs"]
COPY ["Assets/Scripts/Card/Talent.cs", "/app/game/Assets/Scripts/Card/Talent.cs"]
COPY ["Assets/Resources/GameBalance.asset", "/app/game/Assets/Resources/GameBalance.asset"]
COPY ["ProjectSettings/ProjectSettings.asset", "/app/game/ProjectSettings/ProjectSettings.asset"]
ENV AniGame__ProjectPath=/app/game \
    PORT=10000 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 10000
USER $APP_UID
ENTRYPOINT ["dotnet", "BattleLogAnalyzer.dll"]
