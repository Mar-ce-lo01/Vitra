# Vitra 3.0.0 • Midnight Forest

[English](README.en.md) · [Baixar para Windows 11 x64](https://github.com/Mar-ce-lo01/Vitra/releases/latest/download/Vitra-Setup-x64.exe) · [Licença MIT](LICENSE)

![Midnight Forest](SoundFlow/Assets/MidnightForest.png)

Organize músicas e vídeos no Windows 11, crie playlists e retome vídeos de onde parou. O Vitra 3.0.0 traz destinos independentes para MP3 e MP4, o painel **Em reprodução** e atualizações pelo GitHub. A interface está em português do Brasil e a reprodução local funciona offline.

[Site oficial](https://mar-ce-lo01.github.io/Vitra/) · [Instalador completo offline](https://github.com/Mar-ce-lo01/Vitra/releases/download/v3.0.0/Vitra-Setup-Offline-x64.exe) · [SHA-256](https://github.com/Mar-ce-lo01/Vitra/releases/download/v3.0.0/SHA256SUMS.txt) · [Notas e limitações](NOTAS-3.0.0.md)

## Instalar ou atualizar

Escolha apenas um instalador. O botão **Baixar** aponta para a versão estável mais recente. Para instalar o 3.0.0 sem internet, use **Vitra-Setup-Offline-x64.exe**. Confira o SHA-256 da mesma versão e guarde uma cópia do perfil e das mídias antes da atualização.

1. Feche a versão aberta. Se ela estiver minimizada na bandeja, use **Sair** no ícone do aplicativo.
2. Abra o instalador escolhido. Uma instalação reconhecida do SoundFlow ou Vitra oferece **Atualizar** na mesma pasta. Numa instalação nova, aceite a pasta sugerida ou use **Alterar** para escolher onde criar a pasta Vitra.
3. Escolha se quer o atalho da área de trabalho. O instalador cria o atalho do menu Iniciar. Clique em **Instalar** ou **Atualizar** e abra o Vitra.
4. No primeiro uso, siga o guia para escolher as pastas de músicas e vídeos. Também é possível escolhê-las em **Início** ou **Configurações**. O índice é atualizado automaticamente. A primeira leitura de uma coleção grande pode levar alguns minutos.

Para passar do Vitra 2.0 ao 3.0.0, use o instalador uma vez. O guia respeita perfis existentes. Para versões futuras compatíveis, consulte as atualizações em **Configurações**. A instalação automática começa desativada. O Vitra aguarda o término das atividades e reinicia para aplicar a troca.

Depois de uma atualização interna compatível, a opção de restauração usa a cópia local anterior. Se a nova versão falhar ao abrir, o auxiliar tenta reverter a troca. Em caso de interrupção, feche o aplicativo e execute **Vitra.Recovery.exe** na pasta de instalação. A recuperação exige uma cópia íntegra e um banco compatível. A instalação inicial do 3.0.0 sobre o 2.0 não cria uma opção de retorno permanente ao 2.0.

A instalação é por usuário. O instalador público baixa yt-dlp, FFmpeg e FFprobe diretamente dos distribuidores e confere o SHA-256. Reserve cerca de 143 MB de transferência. Depois disso, a reprodução local funciona offline. A reprodução usa os componentes do Windows 11 padrão. Nenhuma instalação separada de Python, VLC, SDK ou runtime é necessária nesse ambiente. Em edições N podem faltar os recursos de mídia do Windows. O executável e o instalador não têm assinatura digital.

### Continuidade dos dados

- Uma instalação anterior reconhecida por `soundflow.install` mantém a pasta existente, inclusive `%LOCALAPPDATA%\Programs\SoundFlow`. Instalações novas sugerem `%LOCALAPPDATA%\Programs\Vitra`. O registro de desinstalação por usuário conserva a chave interna SoundFlow.
- A edição instalada e o executável da pasta `dist` usam `%LOCALAPPDATA%\SoundFlow\soundflow.sqlite`. O Vitra adiciona tabelas ao banco existente para vídeos e transferências. O histórico antigo continua disponível em **Downloads → Histórico**. A lista de recentes é alimentada pela fila do Vitra.
- Para fazer uma cópia pessoal de segurança, feche o aplicativo e copie a pasta inteira indicada em **Configurações → Dados e registros**. Guarde também as pastas de mídia. Alterar a pasta da biblioteca mantém os arquivos no local original.
- Para remover o programa, conclua ou pause os downloads e feche o Vitra. Se a janela ficar na bandeja, clique com o botão direito no ícone e escolha **Sair**. Use **Configurações do Windows → Aplicativos → Aplicativos instalados → Vitra → Desinstalar** ou **Remover** no instalador.
- Por padrão, saem o programa, os atalhos e as cópias de recuperação reconhecidas. O perfil e as mídias ficam. Reinstalar com o mesmo perfil mantém as preferências e não repete o guia concluído.
- **Apagar também meu perfil local** exclui permanentemente configurações, histórico, fila, playlists, favoritos, índices, ferramentas privadas e caches reconhecidos. Na próxima instalação o guia volta. Essa opção sozinha não apaga os arquivos das bibliotecas.
- Para apagar arquivos de mídia ou parciais, abra a lista opcional, marque cada arquivo desejado e confira os caminhos antes de confirmar. A lista pode conter originais pessoais. **A exclusão é permanente e não passa pela Lixeira.** Pastas inteiras, destinos de rede, links, arquivos ausentes e itens não selecionados não são limpos por essa lista.

### Executar diretamente ou usar o ZIP portátil

Para usar a biblioteca do perfil sem registrar uma instalação, abra `dist\Vitra.exe` e mantenha a configuração, os documentos e a pasta `tools` ao lado. No ZIP portátil, extraia tudo numa pasta gravável. A presença de `portable.flag` direciona o banco e o cache para `Dados` ao lado do executável. Quem usava o portátil antigo pode reutilizar sua pasta `Dados` com o programa fechado. Caminhos de arquivos são absolutos e podem mudar em outro computador. Use uma única modalidade de execução.

## Baixar músicas e vídeos

1. Em **Início**, cole um endereço HTTP ou HTTPS. Escolha **Faixa ou vídeo único** ou **Playlist**.
2. Escolha o formato, a qualidade e a pasta. **Baixar** consulta a fonte e abre a prévia. Confira os itens e use **Adicionar à fila** para começar.
3. Marque todos os itens de uma playlist ou apenas alguns. O Vitra usa uma subpasta para a lista e inclui as faixas de áudio concluídas nas playlists musicais.
4. Em **Downloads**, acompanhe o progresso e use os comandos de pausar, continuar, cancelar ou tentar novamente. Após uma interrupção, confira os itens pausados. A retomada do ponto exato depende da origem e dos arquivos parciais. **Limpar finalizados** preserva os arquivos baixados e o histórico de eventos.

| Opção | Comportamento |
|---|---|
| MP3 | 128, 192, 256 ou 320 kbps. O padrão inicial é 320. Melhor disponível usa codificação com taxa variável de alta qualidade. A conversão não recupera detalhes perdidos na fonte. |
| Outros formatos de áudio | M4A, FLAC, WAV e OPUS permanecem em Configurações → Formato de áudio. |
| MP4 | Preferências de 360p, 480p, 720p, 1080p, 1440p, 2160p ou melhor disponível. O padrão inicial é 1080p. A prévia individual usa as resoluções que a fonte informa. |
| Qualidade em playlists | Para cada vídeo o Vitra procura a melhor resolução até o limite escolhido. Informa quando recebe uma inferior. Se só houver resolução maior, o FFmpeg pode reduzir a imagem. |
| Simultâneos e velocidade | De 1 a 4 itens. O limite em KiB/s vale por transferência. Zero libera a velocidade. |
| Duplicatas | Ignorar existentes ou criar uma cópia numerada. Arquivos existentes são preservados. |

Cada formato guarda seu destino. Alternar entre MP3 e MP4 preserva o link. Se a pasta estiver ausente ou sem permissão de escrita, escolha uma pasta disponível antes de baixar. Use **Abrir pasta** nas configurações para localizar os arquivos.

Baixe somente conteúdo próprio ou autorizado. A disponibilidade de cada endereço depende da fonte e do yt-dlp. O Vitra não pede senhas, não importa cookies do navegador e não contorna DRM ou controles de acesso. O título, a duração, a imagem, a resolução, o tamanho e as informações de progresso dependem dos dados fornecidos. Tamanhos com ≈ são estimativas.

## Ouvir e assistir

O botão ao lado do volume abre ou recolhe o painel **Em reprodução**. Ele abre automaticamente na primeira reprodução de um perfil novo e lembra sua escolha. Os controles do painel e da barra inferior compartilham a mesma sessão.

**Músicas** reúne pesquisa, ordenação, filtros, favoritas e playlists. **Importar** copia os arquivos selecionados para a biblioteca e preserva os originais. **Abrir músicas**, Ctrl+O e arrastar para a janela reproduzem arquivos sem copiá-los. A barra de reprodução continua ativa ao navegar. Há fila, busca na faixa, volume, mudo, aleatório e repetição da fila ou da faixa. Quando o Windows disponibiliza uma sessão de mídia, o Vitra publica a faixa e atende aos comandos de reprodução.

**Vídeos** mostra os MP4 em cartões 16:9. Use favoritos, pesquisa, ordenação e **Continuar assistindo**. Abra um MP4 pelo botão da biblioteca ou arraste-o para a janela. O player interno guarda a última posição, aceita arquivos locais SRT e WebVTT e oferece velocidades de 0,5× a 2×. Mova o ponteiro para revelar os controles.

| Tecla | Durante o vídeo |
|---|---|
| Espaço | Reproduzir ou pausar |
| F | Alternar tela cheia |
| Esc | Sair da tela cheia ou voltar à biblioteca |
| ← e → | Voltar ou avançar 10 segundos |
| ↑ e ↓ | Aumentar ou reduzir o volume |
| M | Silenciar ou restaurar o som |

## Preferências e diagnóstico

Em **Configurações**, ajuste início com o Windows, bandeja, avisos, comportamento ao fechar, pastas e padrões de download. A seção de armazenamento estima o espaço das bibliotecas indexadas e o espaço livre nas unidades. **Limpar cache** remove miniaturas e temporários reconhecidos pelo aplicativo quando o player e as tarefas estão livres.

Em **Sobre o Vitra**, confira as versões e consulte atualizações. O aplicativo prefere ferramentas privadas já instaladas na pasta `Ferramentas` dos dados, depois as de `tools`, os links do WinGet e o PATH. A atualização manual valida os arquivos por SHA-256. Para diagnosticar uma falha, confira espaço, rede, permissões da pasta, versões e `Logs\soundflow.log`. Os dados locais podem conter títulos e caminhos. A fila usa a proteção de dados do usuário do Windows para endereços recuperáveis. Alguns links precisam ser colados novamente.

## Compilar no Windows 11 x64

O projeto original segue em `SoundFlow\SoundFlow.csproj`, com C#, WPF, MVVM, .NET Framework 4.8, SQLite do Windows e controles multimídia nativos. O instalador por usuário é a evolução do empacotador existente. As classes de interface ficam em MainWindow e Theme. ViewModels contém navegação e comandos. Services contém SQLite, indexação, processos e players. Models e Infrastructure reúnem tipos, validações e conversores.

Extraia `Vitra-fonte.zip` em um caminho local curto e abra o PowerShell x64 nessa pasta. O processo usa os compiladores do Framework64, metadados WinRT do Windows e curl.exe. A primeira geração do pacote precisa de internet para obter as ferramentas. Os binários verificados ficam em `.build\vendor` para uso posterior.

```powershell
.\build.ps1 -Test -Package
.\tests\Run.ps1 -Transport
.\tests\Run.ps1 -Online
```

Para compilar só o aplicativo use `.\build.ps1`. Para criar os pacotes e verificar o instalador use `.\build.ps1 -Package`. As saídas ficam em `SoundFlow\bin\Release` e `dist`. O teste extra de transporte precisa de uma sessão Windows interativa. O teste online usa duas mídias públicas licenciadas. Consulte [TESTES.md](TESTES.md) para resultados e limites e [LICENCAS.md](LICENCAS.md) para as fontes dos componentes.

## Publicação e contribuições

Para gerar o instalador público, execute .\build.ps1 e depois .\packaging\Public.ps1. O resultado fica em dist\public. O instalador completo produzido com -Package inclui componentes de terceiros. Na release 3.0.0 ele recebe o nome Vitra-Setup-Offline-x64.exe.

Faça um fork, crie um branch e envie um pull request para main. Descreva o problema, a mudança e como testou. Evite incluir dados pessoais, mídias ou binários. O código do Vitra usa a licença MIT. Os componentes externos mantêm suas próprias licenças.
