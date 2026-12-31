using UnityEngine;

namespace GameLab.UI
{
    internal static class BagGaze
    {
        // Two cubic curves follow each leather opening. The neutral focus point is shared with the prefab.
        internal static Material Make(string id,Texture2D texture,float density,float origin)
        {
            var mat=new Material(Resources.Load<Shader>(BagLook.Path+"LivingEye")){hideFlags=HideFlags.HideAndDontSave};
            mat.SetVector("_Paper",new Vector4(240-texture.width*.5f/density,origin,texture.width/density,texture.height/density));
            void Lid(float l,float r,float a,float b,float c,float d,float e,float f,float radius,string iris,string hide,bool slit=false)
            {
                mat.SetVector("_Shape",new Vector4(l,r,radius,slit?1:0));
                mat.SetVector("_Upper",new Vector4(a,b,c,d));
                mat.SetVector("_Lower",new Vector4(a,e,f,d));
                ColorUtility.TryParseHtmlString("#"+iris,out var color);mat.SetColor("_Gem",color);
                ColorUtility.TryParseHtmlString("#"+hide,out var ink);mat.SetColor("_Leather",ink);
            }
            switch(id){
                // Still leather fallback for devices without a floating-point joint palette.
                case "bern":Lid(182.87f,299.57f,138.01f,121.61f,120.6f,132.89f,157.06f,158.9f,22.22f,"FFB843","201B22");break;
                case "hero":Lid(178.40813f,342.12669f,121.47226f,103.33306f,82.48908f,113.04944f,150.4915f,157.94943f,30.53272f,"C2B349","73321A");break;
                case "clock":Lid(172.94259f,309.89082f,124.236f,113.86943f,113.50564f,121.40259f,146.2515f,148.32362f,25.50071f,"7BBDC8","273047");break;
                case "spell":Lid(152.03516f,319.26502f,139.66851f,116.75875f,122.22626f,135.3186f,165.84646f,168.03433f,28.51607f,"71B1EE","28304A");break;
                case "lucia":Lid(175.14712f,310.74859f,121.9858f,106.62671f,94.40652f,115.10747f,150.47735f,152.39118f,24.07417f,"CD5D83","632233");break;
                case "fury":Lid(191.92215f,318.62732f,147.96943f,114.09773f,117.04626f,143.46213f,178.14265f,175.50017f,29.04704f,"EC8733","5D201B");break;
                case "shade":Lid(176.49048f,315.91372f,154.17478f,129.75604f,123.68163f,148.22077f,172.89326f,179.09497f,28.28158f,"6CC39E","20403F");break;
                case "light":Lid(167.95f,310f,126.81f,104.93f,100.83f,122.7f,155.52f,151.41f,24.62f,"FFA938","164247");break;
                case "dark":Lid(170.57f,312f,124.97f,105.09f,99.95f,119.83f,155.82f,150.68f,25.71f,"CB7CF7","462844");break;
                case "myth":Lid(151.57f,317.90f,118.27f,118.82f,88.89f,111.62f,145.99f,148.21f,28.50f,"52EECA","752538");break;
                case "cosmos":Lid(160.24f,322.51f,129.32f,100.00f,99.06f,127.12f,156.82f,155.72f,29.15f,"AEA3FA","413855");break;
                case "witch":Lid(185.41f,338.01f,130.89f,102.54f,100.73f,127.87f,164.06f,160.44f,26.99f,"FA7BCB","824448");break;
                case "eclipse":Lid(169,314,129.6f,121.2f,92.5f,121.2f,150.5f,161.1f,26,"ACC4D7","34303D");break;
                case "letter":Lid(174,319,129,113,91,119,158,161,25,"D28532","77301B");break;
                case "watch": Lid(172,314,122,105,91,116,151,157,25,"D08B39","343128");break;
                case "moon":Lid(177,321,126,112,94,119,154,155,26,"AD72D2","713720");break;
                case "oak":Lid(173,324,131,116,91,125,159,160,26,"9EBD27","73381B");break;
                case "scale":Lid(170,320,133,112,80,124,156,168,39,"F87818","4E2921",true);break;
                case "sun":Lid(175,321,130,111,97,122,160,157,26,"E99B29","7B4519");break;
                case "void": Lid(170,310,132,116,117,132,164,164,26,"EF9E32","602748");break;
                case "wood": Lid(178,325,126,119,105,109,163,151,26,"ABCB36","744121");break;
                case "bin": Lid(183,322,133,115,118,115,163,161,28,"BAC045","54362A");break;
                case "dragon": Lid(174,317,129,109,96,111,165,157,48,"FF8C17","492723",true);break;
                case "stars": Lid(170,319,139,126,109,132,167,169,26,"A979DC","253450");break;
                case "shroom": Lid(172,320,130,126,88,121,160,159,25,"42DBC3","984D28");break;
                case "oven": Lid(170,314,142,121,112,135,163,165,25,"E7992E","943622");break;
                case "loom": Lid(177,325,129,111,101,119,159,162,26,"BD7835","245041");break;
                case "bell": Lid(175,321,143,137,112,143,168,173,26,"C9371D","73301A");break;
                case "left": Lid(170,318,126,118,96,122,147,145,24,"6695BD","465063");break;
            }
            // Each seam is measured in the same local coordinates as its flap. The slider and fangs stay anchored.
            Vector4 seam=id switch {
                "bern"=>new(238.047f,176.2f,8.43f,0),
                "hero"=>new(255.4445f,169.84175f,8.28704f,0),
                "clock"=>new(250.11878f,170.84258f,9.24471f,0),
                "spell"=>new(233.19606f,177.39177f,10.97623f,0),
                "lucia"=>new(246.03165f,162.66958f,13.21442f,0),
                "fury"=>new(252.34671f,189.71892f,8.70276f,0),
                "shade"=>new(244.36677f,192.30204f,11.3786f,0),
                "light"=>new(239.74f,170.91f,8.4f,0),
                "dark"=>new(239.49f,174.45f,8.4f,0),
                "myth"=>new(238.90f,164.95f,8.86f,0),
                "cosmos"=>new(237.69f,174.01f,11.66f,0),
                "witch"=>new(256.89f,182.41f,16.00f,0),
                "void"=>new(241,180,9.2f,0),
                "bin"=>new(244,177,9.1f,0),
                "dragon"=>new(237,173,4.4f,0),
                "wood"=>new(249,175,10.7f,0),
                "stars"=>new(240,178,0,1),
                "shroom"=>new(253,173.5f,7.5f,0),
                "oven"=>new(247,181.7f,7.2f,0),
                "loom"=>new(243,169.7f,6.8f,0),
                "bell"=>new(243,189,5.8f,0),
                "left"=>new(240,166,0,2),
                "oak"=>new(250,175.3f,8.2f,0),
                "moon"=>new(248,171.5f,11,0),
                "scale"=>new(243,175.5f,10.6f,0),
                "sun"=>new(246,174.5f,8.4f,0),
                "letter"=>new(247,171.3f,8.7f,0),
                "eclipse"=>new(244,170.7f,6.3f,0),
                "watch"=>new(246,168.9f,8.4f,0),
                _=>Vector4.zero
            };
            mat.SetVector("_Seam",seam);
            BagAura.Focus(mat,id);
            return mat;
        }
    }
}
