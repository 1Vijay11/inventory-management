public interface ISyncEngine
{
	void Start();            // starts the background loop (safe to call twice)
	Task DrainAsync();       // sends everything that is waiting, oldest first
}