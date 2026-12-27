// FieldKit · 第一作者 GPT-6.3 Astra · 联合作者 开个玩啸（B 站）
using System;
using System.IO;
using System.Reflection;

[assembly:AssemblyVersion("0.6.6.0")]
[assembly:AssemblyFileVersion("0.6.6.6")]
[assembly:AssemblyInformationalVersion(FieldKit.Release.Name)]

namespace FieldKit {
internal static class Release {
 internal const string Name="0.6.6-test6";
 internal const string Title="FieldKit  "+Name+"    /    战地 1 离线模组管理器";
 internal const string Agent="FieldKit-BF1/"+Name;
}
internal static class UserData {
#if FIELDKIT_TEST
 // Test executables never open the player's saved library, keys or launch profile.
 internal static string TestProfile;
 internal static string Local=>TestProfile??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QA-profile");
 internal static string Desktop=>Path.Combine(Local,"Desktop");
#else
 internal static string Local=>Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 internal static string Desktop=>Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
#endif
}
}
