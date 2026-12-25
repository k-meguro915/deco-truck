using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>桜並木のコースを撮影スタジオ（PhotoStudio）で撮るときに渡すもの：おすすめの瞬間と、花びらの演出。</summary>
    public static class PetalPhotoStage
    {
        /// <summary>おすすめの瞬間：雑誌の撮影と同じ場所（PetalPhotos.Spots）を、そこを走った時刻と合わせる。</summary>
        public static List<PhotoMoment> Moments(PetalCourse course, ReplayData data)
        {
            List<PhotoMoment> list = new List<PhotoMoment>();
            foreach (PetalPhotos.Spot s in PetalPhotos.Spots(course))
                list.Add(new PhotoMoment
                {
                    name = s.place,
                    time = TimeAt(course, data, s.s - s.before),
                    eye = PetalPhotos.Eye(course, s),
                    include = s.goal ? PetalPhotos.GatePoints(course) : null,
                    margin = s.goal ? PetalPhotos.GoalMargin : PetalPhotos.Margin,
                });
            return list;
        }

        /// <summary>コースの距離 s を通った時刻。そこまで走っていなければ -1。</summary>
        static float TimeAt(PetalCourse course, ReplayData data, float s)
        {
            for (int k = 0; k < data.truck.Count; k += 2)
                if (course.Path.SAtZ(data.truck[k].pos.z) >= s) return data.truck[k].t;
            return -1f;
        }
    }

    /// <summary>撮影スタジオの「花びらの量」。</summary>
    public class PetalPhotoEffect : IPhotoEffect
    {
        readonly PetalStorm storm;

        /// <summary>finaleAt は、記録の中で大鳥居をくぐった時刻（くぐっていなければマイナス）。</summary>
        public PetalPhotoEffect(PetalStorm storm, float finaleAt, float finaleSeconds)
        {
            this.storm = storm;
            storm.BeginReplay(finaleAt, finaleSeconds);
        }

        public string Name { get { return "花びらの量"; } }
        public float Amount { get { return storm.Amount; } set { storm.Amount = value; } }
        public void Rebuild(ReplayData data, float t) { storm.Rebuild(data, t); }
        public void CameraMoved() { storm.RebuildFall(); }
        public void Step(ReplayData data, float t, float dt) { storm.StepReplay(data, t, dt); }
    }
}
