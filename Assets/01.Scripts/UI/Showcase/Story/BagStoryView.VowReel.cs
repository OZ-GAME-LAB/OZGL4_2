using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 충돌과 수선은 해방 전용 원화에만 효과를 구워 둔다.
        // 화면, 소리, 대사에는 각각 게임의 일시 정지, 음량, 감추기 설정을 적용한다.
        sealed class ReleaseShot
        {
            internal readonly string name;
            internal readonly VideoPlayer picture;
            internal readonly AudioSource sound;
            internal bool failed,started,paused;
            internal float time;
            float preparation;
            internal ReleaseShot(Transform owner,string name,AudioClip clip)
            {
                this.name=name;
                var go=new GameObject(name,typeof(VideoPlayer),typeof(AudioSource));
                go.transform.SetParent(owner,false);
                sound=go.GetComponent<AudioSource>();
                sound.playOnAwake=false;
                sound.spatialBlend=0;
                sound.clip=clip;
                picture=go.GetComponent<VideoPlayer>();
                picture.playOnAwake=false;
                picture.renderMode=VideoRenderMode.APIOnly;
                picture.audioOutputMode=VideoAudioOutputMode.None;
                picture.isLooping=false;
                picture.waitForFirstFrame=true;
                picture.timeUpdateMode=Time.captureDeltaTime>0?VideoTimeUpdateMode.GameTime:VideoTimeUpdateMode.UnscaledGameTime;
                picture.errorReceived+=Failed;
                picture.clip=Resources.Load<VideoClip>("GameLab/Story/"+name);
                if(picture.clip)picture.Prepare();
                else failed=true;
            }
            void Failed(VideoPlayer sender,string reason)
            {
                failed=true;
                sound.Stop();
                Debug.LogWarning(name+" "+reason);
            }
            internal void Step(bool hold,float step,float gain)
            {
                sound.volume=gain*.46f;
                if(!started){
                    if(!picture.isPrepared && !failed){
                        if((preparation+=step)>3f)failed=true;
                        return;
                    }
                    time=0;
                    if(!failed)picture.Play();
                    if(sound.clip)sound.Play();
                    started=true;
                    return;
                }
                if(hold!=paused){
                    paused=hold;
                    if(hold){picture.Pause();sound.Pause();}
                    else{
                        if(picture.frame+1<(long)picture.frameCount)picture.Play();
                        sound.UnPause();
                    }
                }
                if(!hold)time+=step;
            }
            internal void Close()
            {
                picture.errorReceived-=Failed;
                picture.Stop();
                sound.Stop();
                Object.Destroy(picture.gameObject);
            }
        }

        ReleaseShot showing,waiting;
        RawImage projection;
        bool AtBed=>shot=="bandage" && beat.action==BagStory.Interaction.None && beat.who=="나";
        static string ReelFor(string key)=>key switch{
            "vowTurn" or "vowShove" or "vowFall" or "vowDark"=>"VowShoulder",
            "bandage"=>"VowDawn",
            "vowMend" or "vowBread" or "vowSpring" or "vowThumb" or "vowCrooked" or "vowNo" or "vowKeep"=>"VowStitch",
            _=>null
        };
        bool TimedReel=>shot!="bandage" && !root.reduceMotion && ReelFor(shot)!=null;
        bool HoldReel(){
            if(AtBed && (story.Gripped || root.reduceMotion || showing==null || showing.failed))return spokenTime<(root.reduceMotion?.83f:4.22f);
            if(showing!=null && !showing.started && !showing.failed)return true;
            if(showing==null || showing.failed){
                if(shot=="bandage")return !Waiting && !root.reduceMotion && !story.Gripped && spokenTime<3.57f;
                if(shot=="vowMend")return shotTime<(root.reduceMotion?1.6f:3.1f);
                if(ReelFor(shot)=="VowStitch")return shotTime<Max(2.3f,beat.text.Length*.11f);
                return shotTime<VowCut.Hold(shot,root.reduceMotion);
            }
            float end=shot switch{
                "vowTurn"=>3,"vowShove"=>4.51f,"vowFall"=>6.09f,"vowDark"=>6.2f,
                "bandage" when AtBed=>13.8f,
                "bandage" when beat.action==BagStory.Interaction.None=>3.57f,
                "vowMend"=>8,"vowBread"=>16.95f,"vowSpring"=>20.56f,
                "vowThumb"=>22.35f,"vowCrooked"=>26.21f,"vowNo"=>27.49f,"vowKeep"=>33.2f,
                _=>0
            };
            return showing.time<end-.0001f;
        }

        void WarmReel(string id)
        {
            if(root.reduceMotion || id=="VowDawn" && story.Gripped || waiting?.name==id)return;
            waiting?.Close();
            waiting=new ReleaseShot(transform,id,Clip(id));
        }

        void ClearReel()
        {
            showing?.Close();showing=null;
            waiting?.Close();waiting=null;
            if(projection){projection.enabled=false;projection.texture=null;}
        }

        void CueReel()
        {
            var id=ReelFor(shot);
            if(root.reduceMotion || id=="VowDawn" && story.Gripped)id=null;
            if(showing?.name!=id){
                showing?.Close();showing=null;
                if(id!=null){
                    WarmReel(id);
                    showing=waiting;waiting=null;
                }
            }
            if(projection){projection.enabled=false;projection.texture=null;}
            if(shot=="vowHold")WarmReel("VowShoulder");
            if(shot=="vowFound")WarmReel("VowDawn");
            if(shot=="bandage")WarmReel("VowStitch");
        }

        void Project(Texture image)
        {
            if(!projection){
                var go=new GameObject("Release picture",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                projection=go.GetComponent<RawImage>();
                projection.raycastTarget=false;
                var rect=projection.rectTransform;
                rect.SetParent(foundation.rectTransform.parent,false);
                rect.SetSiblingIndex(foundation.rectTransform.GetSiblingIndex());
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                rect.offsetMin=rect.offsetMax=Vector2.zero;
            }
            projection.enabled=true;
            projection.texture=image?image:Texture2D.blackTexture;
        }

        static float Words(float t,float start,float end)=>Rise(t,start,start+.195f)*(1-Rise(t,end-.195f,end));

        bool ProjectReel(bool still)
        {
            string id=ReelFor(shot);
            if(id==null)return false;
            if(still && showing!=null)ClearReel();
            if(air)air.Show(null,0,false);
            if(foreground)foreground.Show(null,0,false);
            if(showing!=null && !showing.failed && writing)FinishLine(true);
            if(showing==null || showing.failed){
                if(id=="VowShoulder")return false;
                if(id=="VowDawn"){
                    Project(Glove("Backdrops/vowBed"));
                    var hand=StoryHands.Pose("bandage",shotTime);
                    LeftHand(ref hand,still);
                    if(story.Gripped){
                        hand.root=new Vector2(1460,487);
                        var f=new VowFrame{key=shot,t=shotTime,rig=hand,size=1.99f,ink=1};
                        foundation.Vow(f,VowPlane.Bed,stitching);
                    }
                    clasp.Perform(hand,StoryForeground.Layer.Response,Glove("replyCels"));
                }else Project(Glove("Backdrops/"+VowCut.Plate(shot)));
                return true;
            }
            bool bed=id=="VowDawn";
            // 한 번 누를 때마다 다음 타격만 풀어 준다. 마지막 응답까지는 다음 컷에 들어가지 않는다.
            float stop=!bed || AtBed?float.MaxValue:beat.action==BagStory.Interaction.None?3.58f:
                strikes==0?4.015f:strikes==1?4.416f:strikes==2?4.816f:float.MaxValue;
            // 감추기 상태에서 다음 대사의 시간까지 흘려보내지 않는다.
            bool waitAtEnd=hidden && !Waiting && !HoldReel();
            showing.Step(book.activeSelf || waitAtEnd || showing.time>=stop,PageDelta,Gain);
            var player=showing.picture;
            Project(player.texture);
            if(bed && beat.action!=BagStory.Interaction.None){advance.enabled=false;return true;}
            float t=showing.time;
            float opacity=shot switch{
                "vowTurn"=>Words(t,1.17f,2.97f),"vowShove"=>Words(t,3.02f,4.50f),
                "vowFall"=>Words(t,4.52f,6.087f),"bandage" when !AtBed=>Words(t,.93f,3.52f),
                "bandage"=>Words(t,5.46f,7.57f),
                "vowBread"=>Words(t,8.68f,11.22f),"vowSpring"=>Words(t,17.33f,20.48f),
                "vowThumb"=>Words(t,20.66f,22.33f),"vowCrooked"=>Words(t,22.37f,24.27f),
                "vowNo"=>Words(t,26.255f,27.48f),"vowKeep"=>Words(t,27.49f,31.13f),_=>0
            };
            caption.alpha=speaker.alpha=opacity;
            advance.enabled=false;
            return true;
        }
    }
}
