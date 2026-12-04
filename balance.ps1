Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioEndpointVolume {
    int RegisterControlChangeNotify(IntPtr p);
    int UnregisterControlChangeNotify(IntPtr p);
    int GetChannelCount(out uint count);
    int SetMasterVolumeLevel(float level, ref Guid ctx);
    int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
    int GetMasterVolumeLevel(out float level);
    int GetMasterVolumeLevelScalar(out float level);
    int SetChannelVolumeLevel(uint ch, float level, ref Guid ctx);
    int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
    int GetChannelVolumeLevel(uint ch, out float level);
    int GetChannelVolumeLevelScalar(uint ch, out float level);
}

[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMMDevice {
    int Activate(ref Guid iid, uint clsCtx, IntPtr pParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
}

[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMMDeviceEnumerator {
    int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
    int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
public class MMDeviceEnumeratorCom { }

public static class StereoBalance {
    static IAudioEndpointVolume GetVol() {
        var en = (IMMDeviceEnumerator)(new MMDeviceEnumeratorCom());
        IMMDevice dev;
        Marshal.ThrowExceptionForHR(en.GetDefaultAudioEndpoint(0, 1, out dev));
        Guid iid = typeof(IAudioEndpointVolume).GUID;
        object o;
        Marshal.ThrowExceptionForHR(dev.Activate(ref iid, 23, IntPtr.Zero, out o));
        return (IAudioEndpointVolume)o;
    }
    public static int Get(uint ch) {
        float v;
        Marshal.ThrowExceptionForHR(GetVol().GetChannelVolumeLevelScalar(ch, out v));
        return (int)Math.Round(v * 100);
    }
    public static void Set(uint ch, int percent) {
        Guid g = Guid.Empty;
        Marshal.ThrowExceptionForHR(GetVol().SetChannelVolumeLevelScalar(ch, percent / 100f, ref g));
    }
}
"@

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

try {
    $curG = [StereoBalance]::Get(0)
    $curD = [StereoBalance]::Get(1)
} catch {
    [System.Windows.Forms.MessageBox]::Show("Impossible de lire le volume.`n$($_.Exception.Message)", "Erreur") | Out-Null
    exit
}

$font  = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold)
$small = New-Object System.Drawing.Font("Segoe UI", 9)

$form = New-Object System.Windows.Forms.Form
$form.Text = "Balance G / D"
$form.ClientSize = New-Object System.Drawing.Size(300, 330)
$form.StartPosition = "CenterScreen"
$form.FormBorderStyle = "FixedDialog"
$form.MaximizeBox = $false
$form.MinimizeBox = $false
$form.TopMost = $true
$form.Font = $small

function New-Channel($letter, $name, $x, $value) {
    $lbl = New-Object System.Windows.Forms.Label
    $lbl.Text = $letter
    $lbl.Font = New-Object System.Drawing.Font("Segoe UI", 18, [System.Drawing.FontStyle]::Bold)
    $lbl.Location = New-Object System.Drawing.Point($x, 10)
    $lbl.Size = New-Object System.Drawing.Size(100, 36)
    $lbl.TextAlign = "MiddleCenter"
    $form.Controls.Add($lbl)

    $sub = New-Object System.Windows.Forms.Label
    $sub.Text = $name
    $sub.Location = New-Object System.Drawing.Point($x, 46)
    $sub.Size = New-Object System.Drawing.Size(100, 18)
    $sub.TextAlign = "MiddleCenter"
    $form.Controls.Add($sub)

    $tb = New-Object System.Windows.Forms.TrackBar
    $tb.Orientation = "Vertical"
    $tb.Minimum = 0
    $tb.Maximum = 100
    $tb.TickFrequency = 10
    $tb.Value = 100 - $value
    $tb.Location = New-Object System.Drawing.Point(($x + 25), 70)
    $tb.Size = New-Object System.Drawing.Size(50, 160)
    $form.Controls.Add($tb)

    $pct = New-Object System.Windows.Forms.Label
    $pct.Text = "$value %"
    $pct.Font = $font
    $pct.Location = New-Object System.Drawing.Point($x, 235)
    $pct.Size = New-Object System.Drawing.Size(100, 24)
    $pct.TextAlign = "MiddleCenter"
    $form.Controls.Add($pct)

    $tb.Add_ValueChanged({ $pct.Text = "$(100 - $tb.Value) %" }.GetNewClosure())
    return $tb
}

$tbG = New-Channel "G" "Gauche" 35 $curG
$tbD = New-Channel "D" "Droit" 165 $curD

$ok = New-Object System.Windows.Forms.Button
$ok.Text = "OK"
$ok.Font = $font
$ok.Location = New-Object System.Drawing.Point(60, 280)
$ok.Size = New-Object System.Drawing.Size(85, 34)
$ok.Add_Click({
    try {
        [StereoBalance]::Set(0, (100 - $tbG.Value))
        [StereoBalance]::Set(1, (100 - $tbD.Value))
        $form.Close()
    } catch {
        [System.Windows.Forms.MessageBox]::Show("Echec : $($_.Exception.Message)", "Erreur") | Out-Null
    }
})
$form.Controls.Add($ok)

$cancel = New-Object System.Windows.Forms.Button
$cancel.Text = "Annuler"
$cancel.Location = New-Object System.Drawing.Point(160, 280)
$cancel.Size = New-Object System.Drawing.Size(85, 34)
$cancel.Add_Click({ $form.Close() })
$form.Controls.Add($cancel)

$form.AcceptButton = $ok
$form.CancelButton = $cancel
[void]$form.ShowDialog()
