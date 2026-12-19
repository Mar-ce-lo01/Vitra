# Verificação do Vitra 3.0.0

O ciclo 3.0.0 abrange fila e indexação, diagnóstico do MP3, instalador, pastas, atualização com recuperação e painel de reprodução. Os testes específicos ficam em tests/PhaseOne.cs, tests/installer, tests/PhaseThree.cs, tests/updates e tests/PhaseFive.cs. Os cenários de falha utilizam perfis isolados. As notas da versão registram os limites conhecidos, inclusive a falha intermitente do MP3 ainda sem reprodução conclusiva.

## Histórico de verificação do Vitra 2.0

Os resultados abaixo correspondem à versão anterior.

Verificação realizada em 16 de dezembro de 2026 em Windows x64, com WPF, Framework64, SQLite do sistema, yt-dlp 2026.12.12 e FFmpeg e FFprobe 9.1 Essentials. Os testes usaram pastas próprias de trabalho e perfis de teste. Nenhuma música ou playlist pessoal foi usada para simular a migração.

## Resultados

| Área | Verificação executada | Resultado |
|---|---|---|
| Compilação e início | MSBuild e compilador do .NET Framework, carregamento do App.xaml, tema, janela e comandos vinculados | Aprovado |
| Compatibilidade com 1.0 | Criação de um banco isolado pelo próprio SoundFlow.exe anterior e abertura com o Vitra. Conferidos pasta, formato WAV, favorito, playlist, histórico, identificador de duplicata e arquivo | Aprovado |
| Interface | Renderização WPF em 940 × 600, 940 × 602, 1270 × 794 e 1280 × 806. Navegação, troca entre áudio e vídeo, preferência 1080p, escolha de 720p e restauração após a prévia | Aprovado |
| Áudio | Conversão e leitura com FFprobe em MP3 a 128, 192, 256, 320 kbps e taxa variável, mais M4A, WAV, FLAC e OPUS. Leitura de capa e metadados | Aprovado |
| Biblioteca musical | Importação por cópia com preservação da origem, favoritos, busca com acentos, ordenação, fila, playlists, atualização ao receber arquivo e persistência | Aprovado |
| Player de áudio | Reprodução local de MP3 e OPUS, pausa, busca, próxima, anterior, repetição, aleatório e volume | Aprovado |
| Playlists | Consultas de feeds RSS locais com o yt-dlp real. Seleção parcial e completa, subpasta, cancelamento, repetição, duplicatas e dois vídeos em paralelo | Aprovado |
| MP4 | Prévia, filtro de variantes por resolução, limite por item, validação de 360p em mídia de teste e aviso de resolução inferior | Aprovado |
| Biblioteca de vídeos | Pasta personalizada, miniaturas 16:9, título, resolução, duração, busca, favoritos, posição persistente e Continuar assistindo | Aprovado |
| Player de vídeo | Reprodução offline com avanço do relógio, busca, ±10 segundos, volume, mudo, 1,5×, legendas SRT e WebVTT, retomada após reabertura | Aprovado |
| Recuperação | Pausa durante transferência real limitada a 128 KiB/s, permanência do arquivo parcial, reabertura do banco, retomada e validação do MP4 final | Aprovado |
| Falhas | Recusa de entradas inválidas, credenciais em URL e SHA-256 incorreto. Nomes reservados, arquivo de origem ausente, nova tentativa e MP4 corrompido | Aprovado |
| Integração com o Windows | Janela nativa sem exibição, sessão de mídia vinculada à janela, título e estado, pausa e retomada, mudança de áudio para vídeo | Aprovado |
| Teclado e controles | Eventos WPF de F, Esc, espaço, setas e M. Conferidos modo da janela, retorno, ocultação após três segundos e tratamento de erro | Aprovado |
| Distribuição | Instalação em pasta isolada, atualização sobre o executável 1.0, substituição de atalho, remoção, preservação de um arquivo extra e nova instalação em pasta com acento | Aprovado no modo de verificação |

A suíte local registrou **90 verificações aprovadas**. A execução separada da janela e painel registrou **17 verificações aprovadas**, incluindo quatro etapas iniciais também usadas na suíte local. Os testes de mídia foram executados com o volume da instância de teste em zero. O estado e a posição dos players foram medidos por software.

### Transferências autorizadas pela internet

As quatro verificações HTTPS passaram com os componentes de `dist\tools`. O FFprobe confirmou os arquivos resultantes.

| Fonte | Resultado medido |
|---|---|
| [Example.ogg, JesseW, CC BY-SA 3.0](https://commons.wikimedia.org/wiki/File:Example.ogg) | MP3 a 192.000 bit/s, 6,104 s, 148.020 bytes |
| [Trailer de Sintel, Blender Foundation](https://media.w3.org/2010/05/sintel/trailer.mp4), [CC BY 3.0](https://durian.blender.org/sharing/) | MP4 H.264 a 854 × 480 com áudio AAC, 52,208 s, 4.369.166 bytes. A solicitação de 1080p recebeu os 480p da fonte. |

O ensaio de playlists usou arquivos gerados localmente e um adaptador restrito aos testes para oferecer URLs de arquivo ao yt-dlp. O aplicativo aceita links HTTP ou HTTPS. A lista de resoluções conhecidas foi testada também com metadados controlados, incluindo uma variante marcada com DRM. Não houve teste de playlist de um serviço remoto nem de mídia real 4K.

### Ocorrências durante o desenvolvimento

- O seletor de qualidade podia ficar em branco ao trocar de formato. A vinculação passou a usar o valor da qualidade. Os testes conferem a seleção na própria janela.
- Um caminho com “&” invalidava o XML de teste. A geração do feed passou a escapar o endereço e a playlist foi processada novamente.
- Uma execução com acesso à internet negou ao FFmpeg em `SoundFlow\bin\Release\tools` a gravação tanto na pasta de trabalho quanto na temporária. A mesma cópia funcionou nos testes locais. O binário da distribuição, com SHA-256 idêntico, concluiu os dois downloads pela internet. Não se determinou a causa da restrição por caminho. Não foram alteradas permissões nem proteções do Windows.
- O Vitra usa um arquivo temporário único quando há uma pasta temporária no mesmo volume. Valida a mídia e publica o arquivo no destino sem substituir arquivos pessoais.

## Como repetir

Na pasta dos fontes, execute no PowerShell x64 os comandos abaixo. A primeira execução do empacotamento precisa de internet para baixar os componentes. Os testes geram dados de trabalho em `.build`.

```powershell
.\build.ps1 -Test -Package
.\tests\Run.ps1 -Transport
.\tests\Run.ps1 -Online
```

A verificação do instalador é automática no empacotamento. Ela carrega o XAML, instala os arquivos, compara os hashes, cria atalhos em pastas isoladas e chama a rotina de remoção. O teste de migração completa usa o binário original guardado localmente em `.build\distribuicao-anterior\SoundFlow.exe`. Sem ele, a suíte avisa que pulou a migração do banco e o teste do instalador utiliza um marcador de compatibilidade. O código de testes não faz parte do aplicativo instalado.

## Limitações conhecidas

- Os controles de mídia foram acionados por software. A tela cheia foi verificada em uma janela nativa oculta. Teclas físicas, reprodução audível, múltiplos monitores, escalas de DPI reais, notificações, bandeja e início após login precisam de validação interativa.
- O teste de instalação preserva o perfil real. Ele não modifica as chaves de desinstalação ou de início automático do usuário. A interação completa com a tela de aplicativos instalados do Windows e com o assistente de desinstalação ficou fora da automação.
- Os pacotes não são assinados digitalmente. A reprodução usa o mecanismo do Windows com conversão temporária pelo FFmpeg quando necessário. Mídias grandes podem exigir tempo e espaço extra. Edições N do Windows podem precisar dos recursos de mídia do sistema.
- Serviços que exigem conta, DRM, autenticação ou um mecanismo JavaScript externo podem recusar links. O programa não inclui navegador, cookies, execução externa de JavaScript ou mecanismos para contornar essas exigências.
- Algumas origens só informam a resolução, o tamanho ou a duração ao baixar. O progresso pode reiniciar por fluxo quando áudio e vídeo chegam separadamente. A retomada depende do servidor e da validade da URL. Se a origem não aceitar retomada, o item pode recomeçar.
- A limpeza de cache limita-se aos arquivos temporários reconhecidos pelo Vitra. Os arquivos parciais de transferências pausadas são reservados para a retomada.
- As legendas locais são de texto simples em SRT ou WebVTT, até 8 MB. Não há renderização de efeitos avançados de legendas.
