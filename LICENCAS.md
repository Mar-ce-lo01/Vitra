# Vitra 3.0.0 • Componentes e licenças

O Vitra chama programas de mídia independentes por meio da linha de comando, sem janelas de terminal. O código do Vitra é MIT. O instalador público obtém os programas externos diretamente dos distribuidores ao instalar. O instalador completo offline inclui os binários x64 abaixo sem alterações. Os documentos originais ficam na subpasta `tools`.

## yt-dlp 2026.12.12

O [projeto yt-dlp](https://github.com/yt-dlp/yt-dlp#licensing) usa a Unlicense. O executável oficial para Windows inclui componentes de terceiros e a distribuição combinada tem termos GPL v3 ou posterior. Os avisos incluem as informações sobre obtenção de fontes dos componentes incorporados.

- [Versão e arquivos oficiais](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.12.12) e [código da versão](https://github.com/yt-dlp/yt-dlp/archive/refs/tags/2026.12.12.zip).
- [Licença do projeto](tools/yt-LICENSE.txt) e [avisos e licenças de terceiros](tools/yt-THIRD_PARTY_LICENSES.txt).
- O SHA-256 de `yt-dlp.exe` é `4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6`.

## FFmpeg e FFprobe 9.1 Essentials

O [FFmpeg](https://ffmpeg.org/legal.html) e o FFprobe são fornecidos na compilação Windows x64 Essentials da [Gyan](https://www.gyan.dev/ffmpeg/builds/), distribuidor indicado na [página de downloads do FFmpeg](https://ffmpeg.org/download.html). Esta compilação declara GNU GPL v3. A licença e a configuração da compilação acompanham os executáveis.

- [Distribuição 9.1](https://github.com/GyanD/codexffmpeg/releases/tag/9.1) e [fontes da revisão 74e4393595](https://github.com/FFmpeg/FFmpeg/commit/74e4393595).
- [Arquivo de fontes do FFmpeg](https://github.com/FFmpeg/FFmpeg/archive/74e4393595.tar.gz), [GPL v3](tools/ffmpeg-LICENSE.txt) e [configuração do distribuidor](tools/ffmpeg-README.txt).
- O SHA-256 do ZIP de origem `ffmpeg-9.1-essentials_build.zip` é `b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd`.

Para redistribuição pública, mantenha os avisos e disponibilize as fontes correspondentes das versões e bibliotecas incluídas segundo os termos aplicáveis. O ZIP do projeto contém os fontes do Vitra e os scripts para baixar os binários. As árvores de código dos programas externos permanecem nos projetos de origem.

## Windows e recursos visuais

O aplicativo usa .NET Framework, WPF, WinRT, Windows Media, fontes do sistema e winsqlite3.dll fornecidos pelo Windows. O núcleo do [SQLite](https://www.sqlite.org/copyright.html) é de domínio público. Os arquivos de sistema não são copiados pelo instalador. Os controles de mídia usam a [integração de janela do Windows](https://learn.microsoft.com/windows/win32/api/systemmediatransportcontrolsinterop/nf-systemmediatransportcontrolsinterop-isystemmediatransportcontrolsinterop-getforwindow).

O cabeçalho Midnight Forest foi gerado para o Vitra a partir da referência fornecida pelo usuário. O arquivo e o registro da criação ficam em `SoundFlow\Assets` nos fontes. O ícone é criado por `packaging\Icon.cs`. As capas e miniaturas da biblioteca provêm dos arquivos locais ou da fonte consultada.

## Mídia usada na verificação

Os testes locais geram mídias sintéticas. O teste opcional com internet utiliza [Example.ogg, JesseW](https://commons.wikimedia.org/wiki/File:Example.ogg), sob [CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/), para a conversão MP3, e o [trailer de Sintel](https://media.w3.org/2010/05/sintel/trailer.mp4), © Blender Foundation | www.sintel.org, [CC BY 3.0](https://durian.blender.org/sharing/), para validar o MP4. Os arquivos de teste não acompanham o produto.
