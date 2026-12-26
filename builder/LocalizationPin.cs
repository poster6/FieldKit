// FieldKit · GPT-6.3 Astra / 开个玩啸
internal static class LocalizationPin {
 // Only these fixed labels may enter diagnostic reports. Never include arbitrary asset names.
 internal const string Codes="US|ZH|JP|WC|PL|IT|BR|ES|SA|TR|FR|GE|MX|RU|OTHER";
 internal static string Label(string name){
   if(name!=null&&name.Length==22&&name.StartsWith("localization/fs_",System.StringComparison.OrdinalIgnoreCase)
      &&name.EndsWith("_loc",System.StringComparison.OrdinalIgnoreCase)){
     var code=name.Substring(16,2).ToUpperInvariant();
     if(System.Array.IndexOf(Codes.Split('|'),code)>=0)return code;
   }
   return "OTHER";
 }
 internal const uint Handler=0xDECFF314u;
 internal const string Path="Plugins/FsLocalizationPlugin.dll";
 internal const string SHA256="34CF5CEB70FA5CF6EC3FB28CFA3C0025E1934822F9EB9906CDE430DB513D9E83";
}
