import unittest

from generate_simulated_data import DATA_SOURCE_LABEL, generate_dataset


class SimulatedDataTests(unittest.TestCase):
    def test_all_rows_are_explicitly_labeled_simulated(self) -> None:
        df = generate_dataset(num_rows=100, seed=7)
        self.assertEqual(len(df), 100)
        self.assertTrue((df["data_source"] == DATA_SOURCE_LABEL).all())
        self.assertTrue((df["simulated_energy_kwh"] > 0).all())


if __name__ == "__main__":
    unittest.main()
