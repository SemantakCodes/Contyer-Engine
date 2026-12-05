using Contyer.Core.Rendering;

namespace Contyer.Core.Sim
{
    public interface ISimulationScene
    {
        void Update(float t, float dt);
        void Render(SoftwareRenderer renderer);
    }
}
