using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;

// Read a fixed, verified release as data. Never execute the vendor installer.
internal static class DriverPackage
{
    const string Download="https://github.com/oblitum/Interception/releases/download/v1.0.1/Interception.zip";
    const string ArchiveHash="AD038963D6413055765128B0B931F6E765147C9916DBA79E65D872B261F9AF10";
    const string ToolHash="E137863A79DA797F08E7A137280FF2A123809044A888FD75CE9C973198915ABE";
    const string Entry="Interception/command line installer/install-interception.exe";
    const int Win7Amd64KeyboardOffset=196176, DriverSize=18536;

    static void Verify(byte[] data,string hash){
        using(var sha=SHA256.Create()){
            if(BitConverter.ToString(sha.ComputeHash(data)).Replace("-","")!=hash)
                throw new InvalidDataException("Interception package checksum mismatch. Installation stopped.");
        }
    }
    internal static byte[] Fetch(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(var client=new WebClient()){
            client.Headers["User-Agent"]="LaptopKeyboardSwitch/3.0";
            return client.DownloadData(Download);
        }
    }
    internal static void Extract(byte[] zip,string dest){
        Verify(zip,ArchiveHash);
        using(var archive=new ZipArchive(new MemoryStream(zip),ZipArchiveMode.Read))
        using(var source=archive.GetEntry(Entry).Open())
        using(var image=new MemoryStream()){
            source.CopyTo(image);
            byte[] installer=image.ToArray();
            Verify(installer,ToolHash);
            using(var file=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))
                file.Write(installer,Win7Amd64KeyboardOffset,DriverSize);
        }
        if(!Setup.Valid(dest))throw new InvalidDataException("Driver hash mismatch.");
        // Only the non-elevated unpacker invokes this system signature checker.
        string powershell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        const string check="-NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'; $s=Get-AuthenticodeSignature -LiteralPath $env:ACER_CHECK_PATH; if($s.Status -ne 'Valid'){exit 2}; if($s.SignerCertificate.Thumbprint -ne '8428E1A5CFBC71D6DAF02A24BBA2847DC37A4284'){exit 3};exit 0\"";
        var p=new ProcessStartInfo(powershell,check){CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory,RedirectStandardError=true};
        p.EnvironmentVariables["PSModulePath"]=Path.Combine(Path.GetDirectoryName(powershell),"Modules");
        p.EnvironmentVariables["ACER_CHECK_PATH"]=dest;
        using(var verifier=Process.Start(p)){
            string error=verifier.StandardError.ReadToEnd();
            verifier.WaitForExit();
            if(verifier.ExitCode!=0)throw new InvalidDataException("Windows could not validate the driver publisher (code "+verifier.ExitCode+"). Installation stopped. "+error);
        }
    }
}
