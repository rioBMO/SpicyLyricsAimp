; Installer Spicy Lyrics for AIMP (Inno Setup 6.5+)
;
; Jangan dikompilasi manual sebelum build: jalankan build-installer.ps1 di folder proyek,
; yang mem-build plugin (dist\x64\SpicyLyricsAimp) lalu mengompilasi file ini dengan versi dari .csproj.
;
; Yang dilakukan installer:
;   - mencari folder AIMP otomatis (registry), menolak kalau AIMP-nya 32-bit
;   - meminta AIMP ditutup dulu
;   - memasang WebView2 Runtime dan Visual C++ Runtime kalau belum ada (diunduh dari Microsoft)
;   - menyalin plugin ke <AIMP>\Plugins\SpicyLyricsAimp\ dan membuat uninstaller

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#define AppName "Spicy Lyrics for AIMP"
#define AppUrl "https://github.com/rioBMO/SpicyLyricsAimp"
#define DistDir "..\dist\x64\SpicyLyricsAimp"
#define PluginSubDir "Plugins\SpicyLyricsAimp"

[Setup]
AppId={{0E67DF11-C077-4102-939B-4AA46071F113}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=rioBMO
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
; Folder yang dipilih = folder AIMP; plugin dipasang ke subfolder Plugins di dalamnya
DefaultDirName={code:GetAimpDir}
AppendDefaultDirName=no
DirExistsWarning=no
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
; unins000.exe/.dat ikut di folder plugin (aman: loader AIMP .NET hanya memindai *.dll)
UninstallFilesDir={app}\{#PluginSubDir}
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\AIMP.exe
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
; /CURRENTUSER di baris perintah hanya untuk uji (memasang ke folder tiruan tanpa izin admin)
PrivilegesRequiredOverridesAllowed=commandline
CloseApplications=yes
RestartApplications=no
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=Output
OutputBaseFilename=SpicyLyricsAimp-Setup-{#AppVersion}

[Languages]
Name: "id"; MessagesFile: "Languages\Indonesian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
id.SelectDirLabel=Pilih folder tempat AIMP terpasang (folder yang berisi AIMP.exe). Plugin akan dipasang ke subfolder Plugins di dalamnya.
en.SelectDirLabel=Choose the folder where AIMP is installed (the folder containing AIMP.exe). The plugin is installed into its Plugins subfolder.
id.NoAimp=AIMP.exe tidak ditemukan di folder ini:%n%1%n%nPilih folder tempat AIMP terpasang.
en.NoAimp=AIMP.exe was not found in this folder:%n%1%n%nChoose the folder where AIMP is installed.
id.Aimp32=AIMP di folder ini versi 32-bit. Plugin ini hanya untuk AIMP 64-bit.%n%nPasang AIMP 64-bit dari aimp.ru, lalu jalankan installer ini lagi.
en.Aimp32=The AIMP in this folder is 32-bit. This plugin only supports 64-bit AIMP.%n%nInstall 64-bit AIMP from aimp.ru, then run this installer again.
id.CloseAimp=AIMP sedang berjalan. Tutup AIMP dulu, lalu klik OK.
en.CloseAimp=AIMP is running. Please close AIMP, then click OK.
id.NeedNet48=Plugin ini butuh .NET Framework 4.8. Pasang dari https://dotnet.microsoft.com/download/dotnet-framework/net48 lalu jalankan installer ini lagi.
en.NeedNet48=This plugin requires .NET Framework 4.8. Install it from https://dotnet.microsoft.com/download/dotnet-framework/net48 and run this installer again.
id.InstallingWebView2=Memasang Microsoft Edge WebView2 Runtime...
en.InstallingWebView2=Installing Microsoft Edge WebView2 Runtime...
id.InstallingVC=Memasang Microsoft Visual C++ Runtime...
en.InstallingVC=Installing Microsoft Visual C++ Runtime...
id.OpenAimp=Buka AIMP sekarang
en.OpenAimp=Open AIMP now
id.Finished=Spicy Lyrics untuk AIMP sudah terpasang.%n%nCara memakai:%n1. Buka AIMP. Kalau diminta, aktifkan plugin baru. Bisa juga lewat Menu → Pengaturan → Plugins, lalu centang "Spicy Lyrics".%n2. Buka jendela lirik lewat Menu AIMP → Spicy Lyrics, atau tekan Ctrl+Shift+L saat jendela AIMP aktif.
en.Finished=Spicy Lyrics for AIMP has been installed.%n%nHow to use:%n1. Open AIMP. If asked, enable the new plugin, or go to Menu → Preferences → Plugins and tick "Spicy Lyrics".%n2. Open the lyrics window from the AIMP menu → Spicy Lyrics, or press Ctrl+Shift+L while the AIMP window is focused.

[InstallDelete]
; Versi lama menaruh WebView2Loader.dll (DLL native) di folder utama plugin, dan itu membuat
; loader AIMP .NET gagal sehingga plugin tidak muncul. Sekarang file itu ada di native\.
Type: files; Name: "{app}\{#PluginSubDir}\WebView2Loader.dll"

[Files]
Source: "{#DistDir}\*"; DestDir: "{app}\{#PluginSubDir}"; Flags: ignoreversion recursesubdirs createallsubdirs

[UninstallDelete]
Type: dirifempty; Name: "{app}\{#PluginSubDir}\web"
Type: dirifempty; Name: "{app}\{#PluginSubDir}"

[Run]
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "{cm:InstallingWebView2}"; Check: WebView2Downloaded; Flags: waituntilterminated
Filename: "{tmp}\vc_redist.x64.exe"; Parameters: "/install /quiet /norestart"; StatusMsg: "{cm:InstallingVC}"; Check: VCRedistDownloaded; Flags: waituntilterminated
Filename: "{app}\AIMP.exe"; Description: "{cm:OpenAimp}"; Flags: postinstall nowait skipifsilent runasoriginaluser

[Code]
const
  WebView2ClientKey = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  AimpUninstallKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\AIMP';
  WebView2Url = 'https://go.microsoft.com/fwlink/p/?LinkId=2124703';
  VCRedistUrl = 'https://aka.ms/vs/17/release/vc_redist.x64.exe';

var
  DownloadPage: TDownloadWizardPage;
  GotWebView2, GotVCRedist: Boolean;

{ ---------------------------------------------------------------- folder AIMP }

function GetAimpDir(Param: String): String;
var
  S: String;
begin
  if RegQueryStringValue(HKLM64, AimpUninstallKey, 'UninstallString', S) or
     RegQueryStringValue(HKLM32, AimpUninstallKey, 'UninstallString', S) or
     RegQueryStringValue(HKCU, AimpUninstallKey, 'UninstallString', S) then
    Result := ExtractFileDir(RemoveQuotes(S))
  else
    Result := ExpandConstant('{commonpf64}\AIMP');
end;

{ Baca kolom "machine" di header PE AIMP.exe: $8664 = 64-bit }
function IsExe64Bit(const FileName: String): Boolean;
var
  Stream: TFileStream;
  Buf: AnsiString;
  PeOffset: Integer;
begin
  Result := False;
  Stream := TFileStream.Create(FileName, fmOpenRead or fmShareDenyNone);
  try
    SetLength(Buf, 64);
    Stream.ReadBuffer(Buf, 64);
    PeOffset := Ord(Buf[61]) or (Ord(Buf[62]) shl 8) or (Ord(Buf[63]) shl 16) or (Ord(Buf[64]) shl 24);
    Stream.Seek(PeOffset + 4, soFromBeginning);
    SetLength(Buf, 2);
    Stream.ReadBuffer(Buf, 2);
    Result := (Ord(Buf[1]) or (Ord(Buf[2]) shl 8)) = $8664;
  finally
    Stream.Free;
  end;
end;

{ Hanya AIMP dari folder yang dipilih yang perlu ditutup }
function IsAimpRunning(const Exe: String): Boolean;
var
  Wmi, Procs: Variant;
  I: Integer;
begin
  Result := False;
  try
    Wmi := CreateOleObject('WbemScripting.SWbemLocator');
    Procs := Wmi.ConnectServer('.', 'root\CIMV2').ExecQuery('SELECT ExecutablePath FROM Win32_Process WHERE Name = ''AIMP.exe''');
    for I := 0 to Procs.Count - 1 do
      if CompareText(Procs.ItemIndex(I).ExecutablePath, Exe) = 0 then
        Result := True;
  except
    { tanpa WMI: lanjut saja, Restart Manager (CloseApplications) tetap menangani file yang terkunci }
  end;
end;

{ ---------------------------------------------------------------- komponen yang dibutuhkan }

function HasNet48: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
end;

function NeedWebView2: Boolean;
var
  Version: String;
begin
  Result := not (
    (RegQueryStringValue(HKLM32, WebView2ClientKey, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')) or
    (RegQueryStringValue(HKCU, WebView2ClientKey, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0')));
end;

{ Proxy aimp_dotnet (C++/CLI) butuh vcruntime140.dll dan msvcp140.dll versi 64-bit }
function NeedVCRedist: Boolean;
begin
  Result := not (FileExists(ExpandConstant('{sys}\vcruntime140.dll')) and FileExists(ExpandConstant('{sys}\msvcp140.dll')));
end;

function WebView2Downloaded: Boolean;
begin
  Result := GotWebView2;
end;

function VCRedistDownloaded: Boolean;
begin
  Result := GotVCRedist;
end;

{ ---------------------------------------------------------------- alur wizard }

function InitializeSetup: Boolean;
begin
  Result := HasNet48;
  if not Result then
    SuppressibleMsgBox(CustomMessage('NeedNet48'), mbCriticalError, MB_OK, IDOK);
end;

procedure InitializeWizard;
begin
  WizardForm.SelectDirLabel.Caption := CustomMessage('SelectDirLabel');
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), nil);
end;

{ '' kalau folder berisi AIMP 64-bit, selain itu pesan kesalahannya }
function CheckAimpDir(const Dir: String): String;
var
  Exe: String;
begin
  Result := '';
  Exe := AddBackslash(Dir) + 'AIMP.exe';
  if not FileExists(Exe) then
    Result := FmtMessage(CustomMessage('NoAimp'), [Dir])
  else if not IsExe64Bit(Exe) then
    Result := CustomMessage('Aimp32');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Error: String;
begin
  Result := True;

  if CurPageID = wpSelectDir then
  begin
    Error := CheckAimpDir(WizardDirValue);
    if Error <> '' then
    begin
      SuppressibleMsgBox(Error, mbError, MB_OK, IDOK);
      Result := False;
    end;
  end

  else if CurPageID = wpReady then
  begin
    { Mode senyap: jawaban bawaan Cancel, supaya tidak berputar terus selama AIMP terbuka }
    while Result and IsAimpRunning(AddBackslash(WizardDirValue) + 'AIMP.exe') do
      Result := SuppressibleMsgBox(CustomMessage('CloseAimp'), mbInformation, MB_OKCANCEL, IDCANCEL) = IDOK;
    if not Result then Exit;

    { Unduh komponen Microsoft yang belum ada (dijalankan di bagian [Run]) }
    if NeedWebView2 or NeedVCRedist then
    begin
      DownloadPage.Clear;
      if NeedWebView2 then DownloadPage.Add(WebView2Url, 'MicrosoftEdgeWebview2Setup.exe', '');
      if NeedVCRedist then DownloadPage.Add(VCRedistUrl, 'vc_redist.x64.exe', '');
      DownloadPage.Show;
      try
        try
          DownloadPage.Download;
          GotWebView2 := NeedWebView2;
          GotVCRedist := NeedVCRedist;
        except
          if DownloadPage.AbortedByUser then
            Result := False
          else
            Result := SuppressibleMsgBox(AddPeriod(GetExceptionMessage), mbError, MB_OKCANCEL, IDOK) = IDOK;
        end;
      finally
        DownloadPage.Hide;
      end;
    end;
  end;
end;

{ Selalu dipanggil sebelum menyalin file, juga di mode senyap (yang melewati halaman-halaman
  di atas). Catatan: unduhan WebView2 / VC++ hanya terjadi di mode biasa (halaman wpReady). }
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := CheckAimpDir(WizardDirValue);
  if (Result = '') and IsAimpRunning(AddBackslash(WizardDirValue) + 'AIMP.exe') then
    Result := CustomMessage('CloseAimp');
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpFinished then
    WizardForm.FinishedLabel.Caption := CustomMessage('Finished');
end;
