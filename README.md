# Media Converter Light

Conversor de video, audio y fotos para Windows. Es un solo `.exe` de unos 70 KB escrito en C#, que usa ffmpeg para hacer las conversiones.

## Qué hace

- Convierte video y audio a otros formatos.
- Comprime archivos MP4 (H.264, CRF 20, audio AAC 192 kbps).
- Convierte fotos HEIC, RAW, JPG, PNG y WEBP. Para abrir HEIC, Windows necesita las extensiones de video HEVC de Microsoft Store.
- Se pueden arrastrar archivos a la ventana.
- Opción de borrar cada original después de convertirlo bien.

## Requisitos

ffmpeg. La aplicación lo busca en este orden: junto al `.exe`, en el PATH y en los paquetes de WinGet. Para instalarlo:

```
winget install ffmpeg
```

## Compilar

No hace falta instalar nada: `build.ps1` usa el compilador de C# que trae Windows (.NET Framework 4.x).

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

Crea `src/icon.ico` y `MediaConverter.exe` en la carpeta del proyecto.

## Versión en PowerShell

`Convertir.ps1` es una versión anterior hecha solo en PowerShell. Se abre con `Convertir.bat` o se usa desde la terminal:

```
powershell -File Convertir.ps1 -Format mp4 -OutDir D:\salida a.mov b.avi
```
