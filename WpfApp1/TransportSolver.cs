using System;
using System.Collections.Generic;
using System.Linq;

namespace WpfApp1
{
    public enum SolveMethod
    {
        NorthWest,
        MinElement,
        Potentials
    }

    public class TransportSolver
    {
        private int m, n;
        private double[,] cost;
        private double[] supply;
        private double[] demand;

        public double[,] InitialPlan { get; private set; }
        public double[,] OptimalPlan { get; private set; }
        public double InitialCost { get; private set; }
        public double OptimalCost { get; private set; }
        public string Log { get; private set; } = "";

        public TransportSolver(double[,] cost, double[] supply, double[] demand)
        {
            this.cost = (double[,])cost.Clone();
            this.supply = (double[])supply.Clone();
            this.demand = (double[])demand.Clone();
            m = supply.Length;
            n = demand.Length;

            Balance();
        }

        private void Balance()
        {
            double sumS = supply.Sum();
            double sumD = demand.Sum();
            if (Math.Abs(sumS - sumD) < 1e-9) return;

            Log += $"Задача открытая: запас={sumS}, потребность={sumD}. Добавлен фиктивный элемент.\n";

            if (sumS > sumD)
            {
                int newN = n + 1;
                var newCost = new double[m, newN];
                for (int i = 0; i < m; i++)
                    for (int j = 0; j < n; j++)
                        newCost[i, j] = cost[i, j];
                var newDemand = new double[newN];
                Array.Copy(demand, newDemand, n);
                newDemand[n] = sumS - sumD;
                cost = newCost;
                demand = newDemand;
                n = newN;
            }
            else
            {
                int newM = m + 1;
                var newCost = new double[newM, n];
                for (int i = 0; i < m; i++)
                    for (int j = 0; j < n; j++)
                        newCost[i, j] = cost[i, j];
                var newSupply = new double[newM];
                Array.Copy(supply, newSupply, m);
                newSupply[m] = sumD - sumS;
                cost = newCost;
                supply = newSupply;
                m = newM;
            }
        }

        public void Solve(SolveMethod method)
        {
            Log = "";
            if (method == SolveMethod.NorthWest)
            {
                Log += " МЕТОД СЕВЕРО-ЗАПАДНОГО УГЛА \n";
                BuildNorthWest();
                Log += $"Стоимость начального плана: {InitialCost:F2}\n";
            }
            else if (method == SolveMethod.MinElement)
            {
                Log += " МЕТОД МИНИМАЛЬНОГО ЭЛЕМЕНТА \n";
                BuildMinElement();
                Log += $"Стоимость начального плана: {InitialCost:F2}\n";
            }
            else if (method == SolveMethod.Potentials)
            {
                Log += " МЕТОД ПОТЕНЦИАЛОВ \n";
                BuildMinElement();
                Log += $"Стоимость начального плана: {InitialCost:F2}\n";
                OptimizePotentials();
                Log += $"Минимальная стоимость перевозок: {OptimalCost:F2}\n";
            }
        }

        private void BuildNorthWest()
        {
            double[,] plan = new double[m, n];
            double[] sLeft = (double[])supply.Clone();
            double[] dLeft = (double[])demand.Clone();

            int ii = 0, jj = 0;
            while (ii < m && jj < n)
            {
                double x = Math.Min(sLeft[ii], dLeft[jj]);
                plan[ii, jj] = x;
                sLeft[ii] -= x;
                dLeft[jj] -= x;
                if (sLeft[ii] < 1e-9) ii++;
                if (dLeft[jj] < 1e-9) jj++;
            }
            InitialPlan = plan;
            InitialCost = CalcCost(plan);
            OptimalPlan = plan;
            OptimalCost = InitialCost;
        }

        private void BuildMinElement()
        {
            double[,] plan = new double[m, n];
            double[] sLeft = (double[])supply.Clone();
            double[] dLeft = (double[])demand.Clone();

            var cells = new List<(int i, int j, double c)>();
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                    cells.Add((i, j, cost[i, j]));

            cells.Sort((a, b) => a.c.CompareTo(b.c));

            foreach (var cell in cells)
            {
                int i = cell.i, j = cell.j;
                double x = Math.Min(sLeft[i], dLeft[j]);
                if (x > 1e-9)
                {
                    plan[i, j] = x;
                    sLeft[i] -= x;
                    dLeft[j] -= x;
                }
            }

            InitialPlan = plan;
            InitialCost = CalcCost(plan);
            OptimalPlan = plan;
            OptimalCost = InitialCost;
        }

        private void OptimizePotentials()
        {
            double[,] plan = (double[,])InitialPlan.Clone();
            int rows = m;
            int cols = n;
            int iter = 0;

            while (true)
            {
                iter++;

                var isBasic = new bool[rows, cols];
                int basicCount = 0;
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                        if (plan[i, j] > 1e-9)
                        {
                            isBasic[i, j] = true;
                            basicCount++;
                        }

                if (basicCount < rows + cols - 1)
                {
                    for (int i = 0; i < rows && basicCount < rows + cols - 1; i++)
                    {
                        for (int j = 0; j < cols && basicCount < rows + cols - 1; j++)
                        {
                            if (!isBasic[i, j] && !CreatesCycle(isBasic, i, j))
                            {
                                isBasic[i, j] = true;
                                basicCount++;
                            }
                        }
                    }
                }

                var (u, v) = CalcPotentials(isBasic);

                double maxDelta = -1e-9;
                int bi = -1, bj = -1;
                for (int i = 0; i < rows; i++)
                {
                    for (int j = 0; j < cols; j++)
                    {
                        if (isBasic[i, j]) continue;
                        double delta = cost[i, j] - (u[i] + v[j]);
                        if (delta < maxDelta)
                        {
                            maxDelta = delta;
                            bi = i; bj = j;
                        }
                    }
                }

                if (bi == -1)
                {
                    Log += $"Оптимум достигнут за {iter} итераций.\n";
                    break;
                }

                var cycle = FindCycle(isBasic, bi, bj);
                if (cycle == null)
                {
                    Log += "Ошибка: цикл пересчета не найден.\n";
                    break;
                }

                double theta = double.MaxValue;
                for (int k = 1; k < cycle.Count; k += 2)
                {
                    var (r, c) = cycle[k];
                    theta = Math.Min(theta, plan[r, c]);
                }

                for (int k = 0; k < cycle.Count; k++)
                {
                    var (r, c) = cycle[k];
                    if (k % 2 == 0)
                        plan[r, c] += theta;
                    else
                    {
                        plan[r, c] -= theta;
                        if (Math.Abs(plan[r, c]) < 1e-9) plan[r, c] = 0;
                    }
                }

                Log += $"Итерация {iter}: стоимость = {CalcCost(plan):F2}\n";
            }

            OptimalPlan = plan;
            OptimalCost = CalcCost(plan);
        }

        private bool CreatesCycle(bool[,] isBasic, int testR, int testC)
        {
            var visitedRows = new bool[m];
            var visitedCols = new bool[n];
            var queue = new Queue<(int, int)>();

            for (int j = 0; j < n; j++)
                if (isBasic[testR, j]) queue.Enqueue((testR, j));
            for (int i = 0; i < m; i++)
                if (isBasic[i, testC]) queue.Enqueue((i, testC));

            visitedRows[testR] = true;
            visitedCols[testC] = true;

            while (queue.Count > 0)
            {
                var (r, c) = queue.Dequeue();

                if (!visitedRows[r])
                {
                    visitedRows[r] = true;
                    for (int j = 0; j < n; j++)
                        if (isBasic[r, j] && j != c) queue.Enqueue((r, j));
                }

                if (!visitedCols[c])
                {
                    visitedCols[c] = true;
                    for (int i = 0; i < m; i++)
                        if (isBasic[i, c] && i != r) queue.Enqueue((i, c));
                }
            }
            return visitedRows[testR] && visitedCols[testC];
        }

        private (double[], double[]) CalcPotentials(bool[,] isBasic)
        {
            var u = new double[m];
            var v = new double[n];
            var uKnown = new bool[m];
            var vKnown = new bool[n];

            u[0] = 0; uKnown[0] = true;

            var queue = new Queue<(int, int)>();
            queue.Enqueue((0, -1));

            while (queue.Count > 0)
            {
                var (r, c) = queue.Dequeue();
                if (c == -1)
                {
                    for (int j = 0; j < n; j++)
                    {
                        if (isBasic[r, j] && !vKnown[j])
                        {
                            v[j] = cost[r, j] - u[r];
                            vKnown[j] = true;
                            queue.Enqueue((-1, j));
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < m; i++)
                    {
                        if (isBasic[i, c] && !uKnown[i])
                        {
                            u[i] = cost[i, c] - v[c];
                            uKnown[i] = true;
                            queue.Enqueue((i, -1));
                        }
                    }
                }
            }
            return (u, v);
        }

        private List<(int, int)> FindCycle(bool[,] isBasic, int startR, int startC)
        {
            var path = new List<(int, int)>();
            var visited = new bool[m, n];

            if (FindCycleDFS(isBasic, startR, startC, startR, startC, true, path, visited))
            {
                path.Insert(0, (startR, startC));
                return path;
            }
            return null;
        }

        private bool FindCycleDFS(bool[,] isBasic, int curR, int curC, int startR, int startC, bool byRow, List<(int, int)> path, bool[,] visited)
        {
            if (byRow)
            {
                for (int j = 0; j < n; j++)
                {
                    if (j == curC) continue;
                    if (curR == startR && j == startC)
                    {
                        return path.Count > 0;
                    }
                    if (isBasic[curR, j] && !visited[curR, j])
                    {
                        visited[curR, j] = true;
                        path.Add((curR, j));
                        if (FindCycleDFS(isBasic, curR, j, startR, startC, false, path, visited)) return true;
                        path.RemoveAt(path.Count - 1);
                        visited[curR, j] = false;
                    }
                }
            }
            else
            {
                for (int i = 0; i < m; i++)
                {
                    if (i == curR) continue;
                    if (i == startR && curC == startC)
                    {
                        return path.Count > 0;
                    }
                    if (isBasic[i, curC] && !visited[i, curC])
                    {
                        visited[i, curC] = true;
                        path.Add((i, curC));
                        if (FindCycleDFS(isBasic, i, curC, startR, startC, true, path, visited)) return true;
                        path.RemoveAt(path.Count - 1);
                        visited[i, curC] = false;
                    }
                }
            }
            return false;
        }

        public double CalcCost(double[,] plan)
        {
            double sum = 0;
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                    sum += plan[i, j] * cost[i, j];
            return sum;
        }

        public int M => m;
        public int N => n;
        public double[,] Cost => cost;
        public double[] Supply => supply;
        public double[] Demand => demand;
    }
}