# ════════════════════════════════════════════════════════════════
# STAGE 1: BUILD
# Usamos la imagen con el SDK completo de .NET 10 para compilar.
# El SDK pesa ~800MB pero NO llega a la imagen final — solo se
# usa en esta etapa intermedia para generar los binarios.
# "AS build" le da un nombre a esta etapa para referenciarla luego.
# ════════════════════════════════════════════════════════════════
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

# Define /app como directorio de trabajo dentro del contenedor.
# Todos los COPY y RUN siguientes operan relativos a esta ruta.
# Sin esto, los archivos quedarían en la raíz / del sistema de archivos.
WORKDIR /app

# ── Truco de Docker Layer Caching ──────────────────────────────
# Copiamos PRIMERO solo los archivos .csproj, antes que cualquier
# código fuente. Docker guarda cada instrucción como una "capa" y
# la reutiliza si no hubo cambios. Al separar esto del código .cs,
# si solo cambia el código (no los paquetes), Docker reutiliza la
# capa del restore y NO vuelve a descargar NuGet. En CI esto puede
# ahorrar 2-3 minutos por build.
#
# También copiamos Itm.Shared.Events.csproj porque Itm.Order.Api.csproj
# tiene un <ProjectReference> a esa librería (contiene OrderCreatedEvent).
# Sin ella, dotnet restore falla con "project not found".
COPY Itm.Shared.Events/Itm.Shared.Events.csproj Itm.Shared.Events/
COPY Itm.Order.Api/Itm.Order.Api.csproj Itm.Order.Api/

# Restaura todos los paquetes NuGet declarados en el .csproj:
# MassTransit.RabbitMQ, AspNetCore.HealthChecks.Rabbitmq, Swashbuckle, etc.
# Esta capa queda cacheada mientras los .csproj no cambien.
RUN dotnet restore Itm.Order.Api/Itm.Order.Api.csproj

# Ahora sí copiamos todo el código fuente de ambos proyectos.
# Esta instrucción viene DESPUÉS del restore para aprovechar el caché:
# si un .cs cambia, Docker invalida desde aquí, pero reutiliza la
# capa anterior con los paquetes ya descargados.
COPY Itm.Shared.Events/ Itm.Shared.Events/
COPY Itm.Order.Api/ Itm.Order.Api/

# Compila y publica el proyecto en modo Release.
# --configuration Release: optimizaciones de producción (sin símbolos debug,
#   con inlining de métodos). Debug es solo para desarrollo local.
# --no-restore: ya restauramos arriba; evita un restore redundante.
# -o /app/publish: carpeta donde quedan los binarios listos para ejecutar.
RUN dotnet publish Itm.Order.Api/Itm.Order.Api.csproj \
    --configuration Release \
    --no-restore \
    -o /app/publish


# ════════════════════════════════════════════════════════════════
# STAGE 2: RUNTIME
# Usamos la imagen de ASP.NET Core Runtime (~220MB), NO el SDK.
# La imagen final NO contiene el compilador, MSBuild, ni fuentes .cs.
# Esto reduce el tamaño en ~580MB y reduce la superficie de ataque.
# ════════════════════════════════════════════════════════════════
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# Mismo directorio de trabajo para el contenedor final.
WORKDIR /app

# Copiamos SOLO los artefactos compilados desde el stage "build".
# --from=build: toma archivos del stage anterior, no del sistema local.
# Todo lo demás (SDK, .cs, obj/, bin/) queda descartado automáticamente.
COPY --from=build /app/publish .

# Documenta que la aplicación escucha en el puerto 8080.
# A partir de .NET 8, ASP.NET Core usa 8080 por defecto en contenedores
# (antes era 80). El cambio fue para evitar requerir privilegios de root
# en Linux, siguiendo las mejores prácticas de seguridad de contenedores.
# EXPOSE no abre el puerto; eso lo hace "docker run -p 8080:8080".
EXPOSE 8080

# Punto de entrada de la aplicación. Usamos la "exec form" (array JSON)
# en lugar de la "shell form" (string). La diferencia crítica: con exec form
# el proceso .NET es PID 1 y recibe directamente las señales del SO (SIGTERM).
# Esto permite un shutdown graceful cuando Docker o Kubernetes detienen el
# contenedor, en lugar de forzar un kill abrupto.
ENTRYPOINT ["dotnet", "Itm.Order.Api.dll"]
