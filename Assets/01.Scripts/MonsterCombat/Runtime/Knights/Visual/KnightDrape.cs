using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters.Knights.Visual
{
    public sealed partial class NativeActor
    {
        BackCloth cape;

        KnightRegalia FittedKit(KnightRegalia source,bool body)
        {
            if (!body || source.stride<=0) return Object.Instantiate(source);
            // 원본 천의 정점과 반동은 읽기만 한다. 기사마다 모든 동작의 천을 복제할 필요가 없다.
            var kit = ScriptableObject.CreateInstance<KnightRegalia>();
            kit.mouth=source.mouth;
            kit.collar=source.collar;
            kit.helm=source.helm;
            kit.rim=source.rim;
            kit.fire=source.fire;
            kit.recoil=source.recoil;
            kit.clothForce=source.clothForce;
            kit.bladeTip=source.bladeTip;
            kit.coating=source.coating;
            kit.clothIndices=source.clothIndices;
            kit.stride=source.stride;
            cape=new BackCloth(source,kit);
            return kit;
        }

        // 검을 들고 숙이는 각도가 원래 망토의 자세와 다르다. 뒷자락만 어깨를 축으로 아래로 돌린다.
        // 갑옷, 앞자락, 어깨 고정점은 원본을 유지하고 기존 KnightMantle에서 법선과 반동을 처리한다.
        sealed class BackCloth
        {
            static readonly Vector3 seam=new(0,-.204f,-.055f);
            static readonly Vector3 hem=new(.051f,-1.618f,-.410f);
            readonly KnightRegalia.Piece binding;
            readonly Vector3[] source, work;
            readonly float[] weight;
            readonly int width, count;
            int current;
            float angle=999, motion=-1;
            Vector3 axis;

            internal BackCloth(KnightRegalia original,KnightRegalia kit)
            {
                binding=System.Array.Find(original.pieces,p=>p.socket=="spine");
                width=kit.stride;
                source=original.drape;
                count=source.Length/width-1;
                work=kit.drape=new Vector3[width*3];
                weight=new float[width];
                for(int j=0;j<width;j++)
                {
                    var p=source[width+j];
                    weight[j]=Ease(-p.y,.227f,1.302f)*Ease(-p.z,-.094f,.14f);
                }
            }

            internal int Sample(NativeActor body)
            {
                var spine=body.rig[19];
                var local=Quaternion.Inverse(spine.rotation*binding.rotation);
                var up=local*Vector3.up;
                float scale=body.props["spine"].transform.lossyScale.y;
                float height=spine.TransformPoint(binding.point).y-body.baseHere.y+Vector3.Dot(up,seam)*scale;
                var line=(hem-seam)*scale;
                float length=line.magnitude;
                float u=body.attackSample>=0 && body.take!=null ?
                    body.take.stride[Min(RoundToInt(body.frame),body.take.End)].x : 0;
                float pull=Clamp01(4*u*(1-u));
                float fall=Clamp(height-.353f-.114f*Sqrt(pull),.12f,length*.966f);
                float drop=Asin(Clamp(-Vector3.Dot(line,up)/length,-.999f,.999f));
                float turn=Clamp(Asin(fall/length)-drop,-.255f,1.092f);
                if(turn>0)turn*=.757f;
                var spin=Vector3.Cross(line,-up).normalized;
                if(Abs(turn-angle)<.006f && Abs(pull-motion)<.004f && Vector3.Dot(spin,axis)>.9996f)
                    return current;
                current=1-current;
                angle=turn; motion=pull; axis=spin;
                var bend=Quaternion.AngleAxis(turn*Rad2Deg,spin);
                int offset=(1+current)*width;
                float sample=Min(count-1,55+24*Sin(PI*Clamp01(body.frame/98)));
                int row=(1+(int)sample)*width;
                int next=Min(row+width,count*width);
                float fraction=sample-(int)sample;
                float floor=.021f-height;
                for(int j=0;j<width;j++)
                {
                    var wave=Vector3.LerpUnclamped(source[row+j],source[next+j],fraction);
                    var rest=Vector3.LerpUnclamped(source[width+j],wave,.28f*pull)-seam;
                    var value=Vector3.LerpUnclamped(rest,bend*rest,weight[j]);
                    float d=Vector3.Dot(value,up)*scale;
                    if(d<floor)value+=up*((floor-d)/scale);
                    work[offset+j]=seam+value;
                }
                return current;
            }
        }
    }
}
