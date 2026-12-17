/** Cuerpo del alta y la edición de una categoría (`Create/UpdateServiceCategoryRequest`). */
export interface ServiceCategoryInput {
  name: string;
  description: string | null;
  color: string | null;
  displayOrder: number;
}
