using System;
using System.Linq;
using UnityEngine;
using static Frontier.CorpsDesk;

namespace Frontier
{
    public sealed partial class FrontierGame
    {
        private AudioSource music;
        private int musicLevel,effectsLevel,tempo;
        private static readonly string[] ChapterNames={"灰原战役","北线远征"};

        private void LoadPreferences()
        {
            musicLevel=Mathf.Clamp(PlayerPrefs.GetInt("Frontier.Music",2),0,4);
            effectsLevel=Mathf.Clamp(PlayerPrefs.GetInt("Frontier.Effects",3),0,4);
            tempo=Mathf.Clamp(PlayerPrefs.GetInt("Frontier.Tempo",1),1,2);
            music=gameObject.AddComponent<AudioSource>();
            music.loop=true;music.playOnAwake=false;ApplyVolume();
        }
        private void ApplyVolume()
        {
            music.volume=.075f*musicLevel;audioPlayer.volume=.17f*effectsLevel;
        }
        private void PlayScore(bool inBattle)
        {
            string name=inBattle?"bgm_war_d_1":"title_bgm";
            if(music.clip!=null && music.clip.name==name)return;
            music.clip=Resources.Load<AudioClip>("CorpsSound/"+name);
            if(music.clip)music.Play();
        }
        private void Title()
        {
            Frame(Page.Title);
            var r=ui.Root;
            ui.Pic(r,"CorpsSeal",76,71,62,62,true);
            ui.Fill(r,"Brass rule",153,86,95,2,Gold);
            ui.Text(r,"F R O N T I E R   C O R P S",152,95,400,28,21,Gold,TextAnchor.MiddleLeft,true);
            ui.Pic(r,"Wordmark",66,145,590,148,true);

            var journal=Corps.sortie;
            var river=ConquestSave.ContinueFromTitle?ConquestSave.Load():null;
            bool pending=journal!=null && journal.stage>=0 && journal.stage<Orders.Length && journal.stage<=Corps.completed;
            string status=pending?Orders[journal.stage].title+"   /   第 "+journal.round+" 回合":
                CorpsSave.Exists?"战役进度    "+Corps.completed+" / "+Orders.Length:"第一章   灰原战役";
            if(river!=null){status="河湾前线   /   第 "+river.round+" 回合";pending=true;}
            ui.Text(r,status,82,578,530,38,22,White);
            ui.Button(r,"Continue",pending?"继续未完战斗":CorpsSave.Exists?"进入司令部":"开始远征",77,626,321,66,EnterCampaign,true);
            ui.Fill(r,"Menu rule",77,733,1286,1,new Color32(208,195,163,150));
            ui.Text(r,"边境战团   /   "+Application.version,78,744,370,48,17,Sub);
            if(CorpsSave.Exists)ui.Link(r,"Reset","重建战团",784,740,145,54,ResetPrompt);
            ui.Link(r,"Manual","作战手册",937,740,145,54,()=>Guide(0,Title));
            ui.Link(r,"Settings","游戏设置",1091,740,145,54,()=>Settings(Title));
            ui.Link(r,"Quit","退出",1261,740,103,54,()=>Confirm("退出游戏","战团与进行中的战斗已在本机保存。","退出",Quit));
        }
        private void EnterCampaign()
        {
            Sound("click_select");
            if(ConquestSave.ContinueFromTitle && ConquestSave.Load() is ConquestCheckpoint river){OpenRiverbend(river);return;}
            if(Corps.sortie!=null && Corps.sortie.stage>=0 && Corps.sortie.stage<Orders.Length && Corps.sortie.stage<=Corps.completed)
            {
                inspected=Corps.sortie.stage;OpenOperation(true);return;
            }
            Corps.sortie=null;CorpsSave.Write(Corps);inspected=Math.Min(Corps.completed,Orders.Length-1);Staff();
        }
        private void ResetPrompt()=>Confirm("重新组建战团","将清除本地战团的军费、战绩，以及主线和征服的未完战斗。","重新开始",()=>{
            Corps=CorpsCampaign.New();CorpsSave.Write(Corps);ConquestSave.Clear();inspected=0;notice="新战团已组建。";Staff();
        });
        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        private Action backPage;
        private void Settings(Action back)
        {
            Frame(Page.Settings);backPage=back;Header("后勤处  /  游戏设置",false);
            var r=ui.Root;var c=ui.Pic(r,"PaperPanel",150,136,1140,523).rectTransform;
            ui.Text(c,"游戏设置",38,19,1015,64,38,Gold);
            Action save=()=>{ApplyVolume();PlayerPrefs.SetInt("Frontier.Music",musicLevel);PlayerPrefs.SetInt("Frontier.Effects",effectsLevel);PlayerPrefs.SetInt("Frontier.Tempo",tempo);PlayerPrefs.Save();Settings(back);};
            ui.Text(c,"背景音乐",40,117,560,58,27,White);
            ui.Button(c,"Music","音量   "+musicLevel*25+"%",687,119,383,55,()=>{musicLevel=(musicLevel+1)%5;save();});
            ui.Text(c,"动作音效",40,218,560,58,27,White);
            ui.Button(c,"Effects","音量   "+effectsLevel*25+"%",687,220,383,55,()=>{effectsLevel=(effectsLevel+1)%5;save();Sound("click_select");});
            ui.Text(c,"敌方行动播放速度",40,319,580,58,27,White);
            ui.Button(c,"Tempo",tempo+" 倍速",687,321,383,55,()=>{tempo=3-tempo;save();});
            ui.Button(c,"Back","返回",687,422,383,58,back,true);
        }
        private void Guide(int topic,Action back)
        {
            Frame(Page.Manual);backPage=back;Header("参谋处  /  作战手册",false);
            var r=ui.Root;string[] names={"出发与整备","移动与交战","任务与战绩"};
            for(int i=0;i<names.Length;i++){int n=i;ui.Button(r,"Guide"+i,names[i],60,155+i*92,287,68,()=>Guide(n,back),n==topic);}
            var c=ui.Pic(r,"PaperPanel",386,122,1002,555).rectTransform;
            ui.Text(c,names[topic],35,28,890,61,37,Gold);
            string[] text={
                "在司令部展开战区地图，点选行动查看目标、时限与报酬。编制页可招募连队，最多同时派出三连。受损连队可用军费整修。晋升后可改装引擎或装甲，也可点连队图像更换技能。\n\n每场主线胜利结算一次军费与战功。重演已完成行动只更新最佳战绩。",
                "点击蓝方棋子，青色六角格标出可到达的位置。平地和道路消耗 1 点机动，森林和丘陵消耗 2 点。河道必须从桥上通过。\n\n移动后可点击射程内的红框敌军攻击。也可从底部指令栏点选兵种技能，再选择高亮目标。攻击或施法后本回合行动结束。点「结束回合」交给敌方。",
                "每处据点有三格。区内每支部队算一票，多数方立即接管，平手维持原归属。双据点须同时控制，守备须守满规定回合。护送须控制仓站，并让补给车抵达旗格。\n\n获胜、完成额外目标、全员归队各得一星。重演可挑战更高星级。"};
            ui.Text(c,text[topic],37,136,626,331,25,White,TextAnchor.UpperLeft);
            ui.Pic(c,topic==0?"Armor":topic==1?"Gun":"Transport",700,144,265,253,true);
            ui.Button(r,"Back","返回",1045,698,342,62,back,true);
        }
        private void PauseOrders()
        {
            if(Battle==null || IsAnimating || Battle.State!=BattleState.Player)return;
            Dismiss();var shade=ui.Fill(ui.Root,"Orders menu",0,0,1440,810,new Color(0,0,0,.77f));shade.raycastTarget=true;modal=shade.rectTransform;
            var c=ui.Pic(modal,"PaperPanel",400,155,640,493).rectTransform;
            ui.Text(c,"战地菜单",33,22,565,65,37,Gold);
            ui.Text(c,Battle.Order.title+"   /   第 "+Battle.Round+" 回合已记录",35,99,560,43,23,Sub);
            ui.Button(c,"Resume","继续行动",33,169,571,59,Dismiss,true);
            ui.Button(c,"Manual","作战手册",33,250,273,56,()=>Guide(1,DrawField));
            ui.Button(c,"Settings","游戏设置",330,250,274,56,()=>Settings(DrawField));
            ui.Button(c,"Suspend","保存并返回标题",33,327,571,58,()=>{SaveSortie();ConquestSave.ContinueFromTitle=Battle.Conquest!=null;ReleaseField();Title();});
            if(Battle.Conquest!=null)ui.Link(c,"ConquestSuspend","保存并回司令部",32,459,575,31,()=>{SaveSortie();ConquestSave.ContinueFromTitle=false;LeaveBattle();});
            ui.Button(c,"Abandon","放弃本次行动",33,405,571,55,Retreat);
        }
    }
}
