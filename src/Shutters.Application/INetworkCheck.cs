namespace Shutters.Application
{
    /// <summary>Shows which devices answer, and helps to find why the others do not.</summary>
    public interface INetworkCheck
    {
        /// <summary>Lists every device of the network, with its address, even those that nobody configured.</summary>
        void ShowNetwork();
    }
}
