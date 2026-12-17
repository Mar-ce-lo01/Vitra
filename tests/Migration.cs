using System;
using System.IO;
using System.Linq;
using System.Reflection;
using SoundFlow;

static partial class Tests
{
    // O teste usa o próprio executável 1.0 guardado localmente antes da atualização.
    static void Migration()
    {
        string binary=Path.Combine(work,"distribuicao-anterior","SoundFlow.exe");
        if(!File.Exists(binary)){Console.WriteLine("Migração ignorada. Binário 1.0 opcional ausente.");return;}
        string path=Directory.CreateDirectory(Path.Combine(root,"Perfil de teste 1.0")).FullName;
        var old=Assembly.LoadFile(binary);
        old.GetType("SoundFlow.Paths").GetField("Root").SetValue(null,path);
        var store=old.GetType("SoundFlow.Store");
        var track=old.GetType("SoundFlow.Track");
        using(var connection=(IDisposable)Activator.CreateInstance(store))
        {
            var t=Activator.CreateInstance(track);
            track.GetProperty("Title").SetValue(t,"Canção antiga",null);
            track.GetProperty("FileName").SetValue(t,sample,null);
            track.GetProperty("Favorite").SetValue(t,true,null);
            track.GetProperty("Added").SetValue(t,DateTime.Now,null);
            store.GetMethod("Set").Invoke(connection,new object[]{"folder",music});
            store.GetMethod("Set").Invoke(connection,new object[]{"format","WAV"});
            store.GetMethod("Save").Invoke(connection,new[]{t});
            store.GetMethod("Favorite").Invoke(connection,new[]{t});
            store.GetMethod("Include").Invoke(connection,new object[]{"Minha lista",sample});
            store.GetMethod("Record").Invoke(connection,new object[]{"Baixada","Canção antiga",sample});
            store.GetMethod("Remember").Invoke(connection,new object[]{"antiga",sample});
        }
        string original=Paths.Root;
        try
        {
            Paths.Root=path;
            using(var db=new Store())
            {
                Check(db.Get("folder","")==music && db.Get("format","")=="WAV" && db.Cached()[sample].Favorite &&
                    db.Members("Minha lista").Single()==sample && db.History().Single().FileName==sample &&
                    db.Copy("antiga")==sample && File.Exists(sample),"Abrir banco da versão 1.0 com favoritos, playlist, preferências, histórico e controle de duplicatas");
            }
        }
        finally { Paths.Root=original; }
    }
}
