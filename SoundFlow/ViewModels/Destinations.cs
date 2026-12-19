using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SoundFlow
{
    public sealed partial class Shell
    {
        int guideStep;
        bool? warningVideo;
        Job warningJob;
        static readonly string[] titles={
            "Onde salvar seus arquivos?", "Cole o link e escolha o formato",
            "Um item ou uma playlist?", "Seus destinos, sempre à mão"
        };
        static readonly string[] tips={
            "Escolha as pastas de músicas e vídeos. Se preferir, faça isso no Início antes do primeiro download.",
            "Em Início, use Colar no campo de link. Em Formato, escolha Áudio (MP3) para ouvir ou Vídeo (MP4) para assistir. Cada formato lembra sua pasta.",
            "Em Conteúdo, selecione Faixa ou vídeo único para baixar um item. Com Playlist, você pode marcar quais itens deseja na prévia antes de adicionar à fila.",
            "Em Configurações → Downloads, use Alterar ao lado de Músicas ou Vídeos. Os arquivos que você já salvou ficam onde estão."
        };
        public string GuideTitle {get{return titles[guideStep];}}
        public string GuideText {get{return tips[guideStep];}}
        public string GuideProgress {get{return "PRIMEIROS PASSOS    ·    "+(guideStep+1)+" DE "+titles.Length;}}
        public bool GuideFolders {get{return guideStep==0;}}
        public string NextText {get{return guideStep==titles.Length-1?"Concluir":"Próximo";}}
        public ICommand GuideBack {get;private set;}
        public ICommand GuideNext {get;private set;}
        public ICommand FixFolder {get;private set;}
        public bool HasFolderWarning {get{return warningVideo.HasValue;}}
        public string DestinationLabel {get{return IsVideo?"Salvar vídeos em":"Salvar músicas em";}}
        public string DestinationAction {get{return !string.IsNullOrEmpty(Destination)?"Alterar pasta":
            IsVideo?"Escolher pasta de vídeos":"Escolher pasta de músicas";}}

        void SetupDestinations()
        {
            PickFolder=new Command(p=>ChooseFolder(false),Error);
            PickVideoFolder=new Command(p=>ChooseFolder(true),Error);
            FixFolder=new Command(p=>ChooseFolder(warningVideo.Value,warningJob),Error,()=>HasFolderWarning);
            GuideBack=Do(p=>MoveGuide(-1),()=>guideStep>0);
            GuideNext=Do(p=>{
                if(guideStep<titles.Length-1)MoveGuide(1);
                else {db.Set("guide","done");Overlay="";}
            });
        }
        void MoveGuide(int change)
        {
            guideStep+=change;
            foreach(string name in new[]{"GuideTitle","GuideText","GuideProgress","GuideFolders","NextText"})Notify(name);
            CommandManager.InvalidateRequerySuggested();
        }
        void DestinationChanged()
        {
            Notify("Destination");Notify("DestinationLabel");Notify("DestinationAction");
            if(HasFolderWarning){Notice="";ClearFolderWarning();}
        }
        void ClearFolderWarning()
        {
            warningVideo=null;warningJob=null;
            Notify("HasFolderWarning");
            CommandManager.InvalidateRequerySuggested();
        }
        async Task ChooseFolder(bool video,Job job=null)
        {
            string path=FolderPicker.Pick(video);
            if(path==null || !ValidateFolder(video,path,job))return;
            Notice="";ClearFolderWarning();
            if(job!=null && job.Retryable && Jobs.Contains(job))
            {
                job.Folder=string.IsNullOrEmpty(job.Source.Playlist)?path:Path.Combine(path,Paths.Clean(job.Source.Playlist,65));
                job.Info="Pasta alterada. Reinicie o download para continuar.";
                db.SaveJob(job);
            }
            if(video)await SwitchVideoFolder(path);
            else await SwitchFolder(path);
        }
        bool ValidateFolder(bool video,string path,Job job=null)
        {
            bool exists=Directory.Exists(path);
            if(exists)
            {
                try
                {
                    var probe=Path.Combine(path,".vitra-"+Guid.NewGuid().ToString("N")+".tmp");
                    using(var stream=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose))
                        stream.WriteByte(0);
                    return true;
                }
                catch(IOException){}
                catch(UnauthorizedAccessException){}
                catch(System.Security.SecurityException){}
            }
            Message((exists?"Não foi possível gravar nesta pasta. ":"")+
                (video?"Escolha uma pasta para salvar este vídeo.":"Escolha uma pasta para salvar este áudio."),true);
            hide.Stop();
            warningVideo=video;warningJob=job;
            Notify("HasFolderWarning");
            CommandManager.InvalidateRequerySuggested();
            return false;
        }
    }
}
