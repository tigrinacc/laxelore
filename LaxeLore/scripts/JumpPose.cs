using Godot;

namespace LaxeLore
{
    /// <summary>
    /// PROJETO: pose de pulo. O Priston Tale não tem pulo nem animação de pulo; este modificador roda depois da
    /// animação que estiver tocando (parado ou correndo) e dobra o corpo: na subida as pernas encolhem (coxas para
    /// a frente, canelas para trás), os braços abrem e o tronco inclina um pouco; na descida volta e as pernas
    /// esticam para a aterrissagem. Progress: 0..1 durante o pulo, negativo fora dele.
    /// </summary>
    public partial class JumpPose : SkeletonModifier3D
    {
        public float Progress = -1;
        /// <summary>Pulo andando/correndo: a animação de corrida já dobra as pernas, então a pose soma bem menos.</summary>
        public bool Moving;
        int pelvis = -1, spine = -1, lThigh, rThigh, lCalf, rCalf, lArm, rArm, lFore, rFore, head;
        Vector3 side, up, fwd;
        bool ready;

        void Setup(Skeleton3D sk)
        {
            int B(string n) => sk.FindBone(n);
            pelvis = B("Bip01 Pelvis"); spine = B("Bip01 Spine"); head = B("Bip01 Head");
            lThigh = B("Bip01 L Thigh"); rThigh = B("Bip01 R Thigh"); lCalf = B("Bip01 L Calf"); rCalf = B("Bip01 R Calf");
            lArm = B("Bip01 L UpperArm"); rArm = B("Bip01 R UpperArm"); lFore = B("Bip01 L Forearm"); rFore = B("Bip01 R Forearm");
            if (pelvis < 0 || lThigh < 0 || rThigh < 0 || head < 0) return;
            // eixos do corpo no espaço do esqueleto, pela pose de descanso: lado (direita → esquerda), cima, frente
            Vector3 P(int b) => sk.GetBoneGlobalRest(b).Origin;
            side = (P(lThigh) - P(rThigh)).Normalized();
            up = (P(head) - P(pelvis)).Normalized();
            fwd = side.Cross(up).Normalized();
            up = fwd.Cross(side).Normalized();
            ready = true;
        }

        void Turn(Skeleton3D sk, int bone, Vector3 axis, float deg)
        {
            if (bone < 0 || deg == 0) return;
            var gp = sk.GetBoneGlobalPose(bone);
            var rot = new Basis(axis, Mathf.DegToRad(deg));
            sk.SetBoneGlobalPose(bone, new Transform3D(rot * gp.Basis, gp.Origin));
        }

        public override void _ProcessModification()
        {
            var sk = GetSkeleton();
            if (sk == null || Progress < 0 || Progress > 1) return;
            if (!ready) { Setup(sk); if (!ready) return; }
            float t = Progress;
            // encolhe rápido na subida, segura no alto e estica antes de tocar o chão
            float tuck = t < 0.35f ? Mathf.SmoothStep(0, 1, t / 0.35f) : t < 0.7f ? 1 : Mathf.SmoothStep(1, 0, (t - 0.7f) / 0.3f);
            float lean = Mathf.Sin(t * Mathf.Pi);
            // parado: encolhe moderado; correndo: só um toque (a corrida já levanta os joelhos)
            float k = Moving ? 0.35f : 1f;
            Turn(sk, spine, side, 6 * lean * Sign * k);
            Turn(sk, lThigh, side, -32 * tuck * Sign * k);
            Turn(sk, rThigh, side, -24 * tuck * Sign * k);
            Turn(sk, lCalf, side, 50 * tuck * Sign * k);
            Turn(sk, rCalf, side, 40 * tuck * Sign * k);
            Turn(sk, lArm, fwd, 28 * lean * ArmSign);
            Turn(sk, rArm, fwd, -28 * lean * ArmSign);
            Turn(sk, lFore, side, -18 * lean * Sign);
            Turn(sk, rFore, side, -18 * lean * Sign);
        }

        /// <summary>Sentido da rotação no eixo lateral (ajustado pelo teste de captura).</summary>
        public static float Sign = 1;
        /// <summary>Sentido de abrir os braços para fora do corpo (eixo da frente).</summary>
        public static float ArmSign = 1;
    }
}
