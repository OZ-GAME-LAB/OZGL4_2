using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class TalkingBag
    {
        internal const float UnfoldAt = .33f;
        float arrivalTime, landing = 1;
        bool sliding, unfolding;
        RectTransform carrier;
        Vector2 home;
        Quaternion homeRotation;
        CanvasGroup arrivalInput;
        bool previousInput, previousRaycasts;
        AudioClip sweep, openSound;

        public bool Arriving { get; private set; }

        internal void Arrive(float delay, AudioClip slideClip, AudioClip openClip)
        {
            if (!isActiveAndEnabled || !root || root.reduceMotion || Arriving) return;
            carrier = (RectTransform)transform;
            home = carrier.anchoredPosition;
            homeRotation = carrier.localRotation;
            if (TryGetComponent(out arrivalInput))
            {
                previousInput = arrivalInput.interactable;
                previousRaycasts = arrivalInput.blocksRaycasts;
                arrivalInput.interactable = arrivalInput.blocksRaycasts = false;
            }
            sweep = slideClip;
            openSound = openClip;
            arrivalTime = -delay;
            sliding = unfolding = false;
            Arriving = true;
            SetFolded(true, false);
            AdvanceArrival(0, false);
        }

        static float Glide(float value)
        {
            float t = Mathf.Clamp01(value);
            return t*t*t*(t*(6*t-15)+10);
        }

        void AdvanceArrival(float dt, bool reduce)
        {
            if (reduce)
            {
                FinishArrival();
                return;
            }
            arrivalTime += dt;
            float age = Mathf.Max(0, arrivalTime);
            if (!sliding && age > 0)
            {
                sliding = true;
                root.Play(sweep);
                face.Look(new Vector2(.8f, -.14f), UnfoldAt+.04f);
            }
            if (!unfolding && age >= UnfoldAt)
            {
                unfolding = true;
                SetFolded(false, true, false);
                face.Look(new Vector2(.21f, .65f), style.bag.foldSeconds*.8f);
                root.Play(openSound);
            }

            // 손잡이가 먼저 멎고 아랫단이 내려오며 중심 이동
            float t = Mathf.Clamp01(age / .43f);
            float slide = Glide(t/.81f);
            float brake = Glide((age-.285f)/.235f);
            float fold = Mathf.Clamp01((age-UnfoldAt)/Mathf.Max(.01f,style.bag.foldSeconds));
            float weight = Mathf.Sin(fold*Mathf.PI);
            float drift = Mathf.Sin(t*Mathf.PI);
            float x = Mathf.Lerp(-665,13,slide) - 13*brake;
            float y = -27*(1-slide) + 13*drift - 8*weight;
            carrier.anchoredPosition = home + new Vector2(x,y);
            carrier.localRotation = homeRotation * Quaternion.Euler(0,0,6*(1-slide)-2.1f*drift+.68f*weight);
            if (fold >= 1) EndArrival();
        }

        internal void FinishArrival()
        {
            if (!Arriving) return;
            EndArrival();
            SetFolded(false, false);
        }

        void EndArrival()
        {
            if (!Arriving) return;
            Arriving = false;
            carrier.anchoredPosition = home;
            carrier.localRotation = homeRotation;
            if (arrivalInput)
            {
                arrivalInput.interactable = previousInput;
                arrivalInput.blocksRaycasts = previousRaycasts;
            }
        }
    }
}
