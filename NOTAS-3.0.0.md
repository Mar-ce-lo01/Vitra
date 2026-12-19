# Vitra 3.0.0 · Midnight Forest para Windows 11 x64

## Instalar ou atualizar

**Quem usa o Vitra 2.0.0 precisa executar o novo instalador uma vez** para receber o atualizador e o novo desinstalador. Faça uma cópia do perfil e das mídias, feche o aplicativo com **Sair** na bandeja e escolha **Atualizar** na pasta reconhecida. Não é preciso desinstalar. As bibliotecas, playlists, favoritos, histórico e preferências são preservados.

- **Vitra-Setup-x64.exe** é o instalador recomendado. Ele baixa e verifica cerca de 143 MB de ferramentas durante a instalação.
- **Vitra-Setup-Offline-x64.exe** inclui as ferramentas e permite instalar sem internet.
- **Vitra-Update-x64.zip** é exclusivo do atualizador interno. Não o extraia sobre a instalação.
- **SHA256SUMS.txt** reúne os hashes dos quatro arquivos. Compare o resultado de `Get-FileHash .\Vitra-Setup-x64.exe -Algorithm SHA256` com a linha correspondente antes de executar. Se houver diferença, descarte a cópia.
- **Vitra-fonte.zip** contém os fontes e scripts validados. Para a documentação de publicação, consulte a [tag v3.0.0](https://github.com/Mar-ce-lo01/Vitra/tree/v3.0.0).

## Novidades e correções

- O instalador mostra a etapa atual e o percentual quando conhece o tamanho da transferência.
- O guia de primeiro uso permite escolher pastas distintas para MP3 e MP4. Trocar de formato mantém o link e recupera o destino. O Vitra verifica a permissão de escrita antes de iniciar.
- O vídeo concluído aparece na biblioteca enquanto a fila continua, sem exigir reinício nem duplicar o item.
- O painel **Em reprodução** sincroniza capa, favoritos, progresso, volume e controles com a barra inferior. A preferência de exibição permanece após reiniciar.
- Em **Configurações**, consulte versões estáveis no GitHub. A atualização automática começa desligada e aguarda a fila e a reprodução terminarem.
- O desinstalador bloqueia a remoção com o aplicativo aberto, evitando a exclusão parcial observada anteriormente. Por padrão, mantém o perfil e as mídias. Limpar o perfil faz o guia voltar. Apagar mídias exige seleção e confirmação e é permanente.

## Recuperação e limites conhecidos

Após uma atualização interna compatível, use **Restaurar versão anterior** em **Configurações**. Se o aplicativo não abrir após uma interrupção, feche-o e execute **Vitra.Recovery.exe** na instalação. A recuperação exige uma cópia íntegra e compatível. Ela não restaura dados pessoais e a migração inicial não cria retorno permanente ao 2.0.0.

- Há relatos de falha intermitente na primeira conversão de MP3. A última validação não reproduziu a falha. Anote a etapa e o código, confira as permissões e use **Reiniciar**.
- O Windows pode bloquear temporariamente a substituição do executável. Em um ensaio houve reversão segura com arquivo temporário remanescente. A repetição passou.
- O guia cobre pastas, formato, conteúdo e configurações. Não apresenta todas as áreas da interface.
- Os instaladores não têm assinatura Authenticode. O Windows pode exibir avisos.
- A validação isolada não incluiu a remoção pelo painel nativo em Windows limpo ou a verificação de registro único nessa máquina. O instalador público usou cache verificado na rodada final. As versões adjacentes no teste de recuperação foram simuladas.

## Licenças e fontes

Vitra sob MIT. O instalador completo inclui yt-dlp 2026.12.12 e FFmpeg/FFprobe 9.1 Essentials. Consulte os [créditos, fontes e licenças](https://github.com/Mar-ce-lo01/Vitra/blob/v3.0.0/LICENCAS.md), o [código do yt-dlp](https://github.com/yt-dlp/yt-dlp/archive/refs/tags/2026.12.12.zip), os [componentes incluídos e como obter as fontes](https://github.com/Mar-ce-lo01/Vitra/blob/v3.0.0/tools/yt-THIRD_PARTY_LICENSES.txt), as [fontes do FFmpeg](https://github.com/FFmpeg/FFmpeg/archive/74e4393595.tar.gz) e a [configuração da compilação](https://github.com/Mar-ce-lo01/Vitra/blob/v3.0.0/tools/ffmpeg-README.txt). Use apenas mídias próprias ou autorizadas.
