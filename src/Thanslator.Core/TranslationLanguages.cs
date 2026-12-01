namespace Thanslator.Core;

public static class TranslationLanguages
{
    public static string Label(string code) => code switch {
        "auto"=>"自动识别","en"=>"英语","zh-Hans"=>"简体中文","zh-Hant"=>"繁体中文","ja"=>"日语","ko"=>"韩语","fr"=>"法语","de"=>"德语","es"=>"西班牙语",
        "it"=>"意大利语","pt"=>"葡萄牙语","ru"=>"俄语","nl"=>"荷兰语","da"=>"丹麦语","no"=>"挪威语","sv"=>"瑞典语",_=>code };
}
