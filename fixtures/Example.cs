namespace Demo
{
    public class Counter
    {
        #region Fields
        private const string A = "";
        private int _value;
        #endregion

        #region Properties
        public int Value => _value;
        #endregion

        #region Methods
        // dfdf
        public void Reset() => _value = 0;
        /// <summary>
        /// sdfsdfs
        /// </summary>
        [Applier]
        private void Increment() => _value++;
        #endregion
    }
}
